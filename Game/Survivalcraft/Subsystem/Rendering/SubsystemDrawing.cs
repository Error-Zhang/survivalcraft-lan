using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Engine;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("Drawing")]
    public class SubsystemDrawing : Subsystem {
        readonly Dictionary<IDrawable, bool> m_drawables = [];

        readonly record struct DrawCommand(int Order, int Sequence, IDrawable Drawable) : IComparable<DrawCommand> {
            public int CompareTo(DrawCommand other) {
                int orderComparison = Order.CompareTo(other.Order);
                return orderComparison != 0 ? orderComparison : Sequence.CompareTo(other.Sequence);
            }
        }

        sealed class DrawPass {
            public Camera Camera;
            public readonly List<IDrawable> Drawables = [];
            public readonly List<DrawCommand> Commands = [];
        }

        readonly List<DrawPass> m_drawPasses = [];
        int m_drawDepth;

        readonly Dictionary<Type, DebugInfo> m_debugInfos = [];
        public bool UpdateTimeDebug = false;

        public int DrawablesCount {
            get {
                lock (m_drawables) {
                    return m_drawables.Count;
                }
            }
        }

        internal bool TryGetDebugInfoForTesting(Type type, out DebugInfo debugInfo) =>
            m_debugInfos.TryGetValue(type, out debugInfo);

        public void AddDrawable(IDrawable drawable) {
            lock (m_drawables) {
                if (!m_drawables.TryAdd(drawable, true)) {
                    Log.Error($"SubsystemDrawing: Drawable [{drawable.GetType().ToString()}] already added.");
                }
            }
        }

        public void RemoveDrawable(IDrawable drawable) {
            lock (m_drawables) {
                m_drawables.Remove(drawable);
            }
        }

        public virtual void Draw(Camera camera) {
            for (int index = 0; index < m_drawDepth; index++) {
                if (ReferenceEquals(m_drawPasses[index].Camera, camera)) {
                    // 同一相机回到当前绘制链时停止递归，独立相机仍可绘制。
                    return;
                }
            }

            if (m_drawDepth == m_drawPasses.Count) {
                m_drawPasses.Add(new DrawPass());
            }
            DrawPass pass = m_drawPasses[m_drawDepth++];
            pass.Camera = camera;
            try {
                PrepareDrawCommands(pass);
                bool measure = UpdateTimeDebug;
                foreach (DrawCommand command in pass.Commands) {
                    long start = measure ? Stopwatch.GetTimestamp() : 0;
                    try {
                        command.Drawable.Draw(camera, command.Order);
                    }
                    catch (Exception error) {
                        Log.Error($"{command.Drawable.GetType().Name} 的绘制回调失败：{error}");
                    }
                    finally {
                        if (measure) {
                            RecordDrawTime(command.Drawable.GetType(), Stopwatch.GetTimestamp() - start);
                        }
                    }
                }
            }
            finally {
                pass.Camera = null;
                pass.Drawables.Clear();
                pass.Commands.Clear();
                m_drawDepth--;
            }
        }

        void RecordDrawTime(Type type, long elapsed) {
            if (!m_debugInfos.TryGetValue(type, out DebugInfo info)) {
                info = new DebugInfo();
                m_debugInfos.Add(type, info);
            }
            info.Counter++;
            info.TotalTicksCosted += elapsed;
            if (elapsed > info.MaxTicksCosted1) {
                info.MaxTicksCosted2 = info.MaxTicksCosted1;
                info.MaxTicksCosted1 = elapsed;
            }
            else if (elapsed > info.MaxTicksCosted2) {
                info.MaxTicksCosted2 = elapsed;
            }
        }

        void PrepareDrawCommands(DrawPass pass) {
            lock (m_drawables) {
                pass.Drawables.AddRange(m_drawables.Keys);
            }

            // 注册表只在复制时加锁。扩展的顺序属性可以在此后增删对象或绘制其它相机。
            List<DrawCommand> drawCommands = pass.Commands;
            foreach (IDrawable drawable in pass.Drawables) {
                try {
                    foreach (int order in drawable.DrawOrders) {
                        drawCommands.Add(new DrawCommand(order, drawCommands.Count, drawable));
                    }
                }
                catch (Exception error) {
                    Log.Error($"读取 {drawable.GetType().Name} 的绘制顺序失败：{error}");
                }
            }
            drawCommands.Sort();

            // 延续同序号命令的绘制顺序，第一次收集到的命令绘制在这一组的最后。
            Span<DrawCommand> commands = CollectionsMarshal.AsSpan(drawCommands);
            int first = 0;
            while (first < commands.Length) {
                int next = first + 1;
                while (next < commands.Length && commands[next].Order == commands[first].Order) {
                    next++;
                }
                if (next > first + 1) {
                    DrawCommand firstCommand = commands[first];
                    commands[(first + 1)..next].CopyTo(commands[first..next]);
                    commands[next - 1] = firstCommand;
                }
                first = next;
            }
        }
        public override void Load(ValuesDictionary valuesDictionary) {
            foreach (IDrawable item in Project.FindSubsystems<IDrawable>()) {
                AddDrawable(item);
            }
        }

        public override void Save(ValuesDictionary valuesDictionary) {
            if (UpdateTimeDebug) {
                int maxTypeNameLength = 1;
                if (m_debugInfos.Keys.Count > 0) {
                    maxTypeNameLength = m_debugInfos.Keys.Max(type => type.FullName?.Length ?? 0) + 1;
                }
                StringBuilder stringBuilder = new();
                stringBuilder.AppendLine("====== SubsystemDrawing Performance Analyze ======");
                stringBuilder.Append("TypeName".PadRight(maxTypeNameLength));
                stringBuilder.Append("    Counter   TotalTime AverageTime    MaxTime1    MaxTime2");
                foreach ((Type type, DebugInfo info) in m_debugInfos.OrderByDescending(pair => pair.Value.TotalTicksCosted)) {
                    stringBuilder.AppendLine();
                    stringBuilder.Append(type.FullName?.PadRight(maxTypeNameLength));
                    stringBuilder.Append(info.Counter.ToString().PadLeft(11));
                    stringBuilder.Append($"{(float)info.TotalTicksCosted / Stopwatch.Frequency * 1000:F}ms".PadLeft(12));
                    stringBuilder.Append($"{(float)info.TotalTicksCosted / info.Counter / Stopwatch.Frequency * 1000000f:F}μs".PadLeft(12));
                    stringBuilder.Append($"{(float)info.MaxTicksCosted1 / Stopwatch.Frequency * 1000000f:F}μs".PadLeft(12));
                    stringBuilder.Append($"{(float)info.MaxTicksCosted2 / Stopwatch.Frequency * 1000000f:F}μs".PadLeft(12));
                }
                Log.Information(stringBuilder.ToString());
                m_debugInfos.Clear();
            }
        }

        public override void OnEntityAdded(Entity entity) {
            foreach (IDrawable item in entity.FindComponents<IDrawable>()) {
                bool skipVanilla = false;
                ModsManager.HookAction(
                    "OnIDrawableAdded",
                    loader => {
                        loader.OnIDrawableAdded(this, item, skipVanilla, out bool skip);
                        skipVanilla |= skip;
                        return false;
                    }
                );
                if (!skipVanilla) {
                    AddDrawable(item);
                }
            }
        }

        public override void OnEntityRemoved(Entity entity) {
            foreach (IDrawable item in entity.FindComponents<IDrawable>()) {
                RemoveDrawable(item);
            }
        }
    }
}
