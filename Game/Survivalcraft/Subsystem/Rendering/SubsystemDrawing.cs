using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Engine;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("Drawing")]
    public class SubsystemDrawing : Subsystem {
        public Dictionary<IDrawable, bool> m_drawables = [];

        readonly record struct DrawCommand(int Order, int Sequence, IDrawable Drawable) : IComparable<DrawCommand> {
            public int CompareTo(DrawCommand other) {
                int orderComparison = Order.CompareTo(other.Order);
                return orderComparison != 0 ? orderComparison : Sequence.CompareTo(other.Sequence);
            }
        }

        readonly List<DrawCommand> m_drawCommands = [];

        public Dictionary<Type, DebugInfo> m_debugInfos = [];
        public Stopwatch m_debugStopwatch = new();
        public bool UpdateTimeDebug = false;

        public int DrawablesCount {
            get {
                lock (m_drawables) {
                    return m_drawables.Count;
                }
            }
        }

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
            PrepareDrawCommands();
            if (UpdateTimeDebug) {
                m_debugStopwatch.Start();
            }
            foreach (DrawCommand command in m_drawCommands) {
                long ticks = UpdateTimeDebug ? m_debugStopwatch.ElapsedTicks : 0;
                try {
                    command.Drawable.Draw(camera, command.Order);
                }
                catch (Exception e) {
                    Log.Error($"SubsystemDrawing: Drawable [{command.Drawable.GetType().ToString()}] Draw failed. {e}");
                }
                finally {
                    if (UpdateTimeDebug) {
                        Type type = command.Drawable.GetType();
                        long ticksCosted = m_debugStopwatch.ElapsedTicks - ticks;
                        if (!m_debugInfos.TryGetValue(type, out DebugInfo info)) {
                            info = new DebugInfo();
                            m_debugInfos.Add(type, info);
                        }
                        info.Counter++;
                        info.TotalTicksCosted += ticksCosted;
                        if (ticksCosted > info.MaxTicksCosted1) {
                            info.MaxTicksCosted1 = ticksCosted;
                        }
                        else if (ticksCosted > info.MaxTicksCosted2) {
                            info.MaxTicksCosted2 = ticksCosted;
                        }
                    }
                }
            }
            m_debugStopwatch.Reset();
        }

        void PrepareDrawCommands() {
            m_drawCommands.Clear();
            lock (m_drawables) {
                foreach (IDrawable drawable in m_drawables.Keys) {
                    foreach (int order in drawable.DrawOrders) {
                        m_drawCommands.Add(new DrawCommand(order, m_drawCommands.Count, drawable));
                    }
                }
            }
            m_drawCommands.Sort();

            // 延续同序号命令的绘制顺序，第一次收集到的命令绘制在这一组的最后。
            Span<DrawCommand> commands = CollectionsMarshal.AsSpan(m_drawCommands);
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
