using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using TemplatesDatabase;

namespace GameEntitySystem {
    internal static class SubsystemDependencies {
        enum VisitState : byte {
            Unvisited,
            Visiting,
            Scheduled
        }

        struct Declaration(string name, string[] dependencies) {
            public readonly string Name = name;
            public readonly string[] Dependencies = dependencies;
            public VisitState State;
        }

        public static IReadOnlyList<string> GetLoadOrder(string projectName, IEnumerable<ValuesDictionary> members) {
            members.TryGetNonEnumeratedCount(out int memberCount);
            Dictionary<string, int> indices = new(memberCount, StringComparer.Ordinal);
            List<Declaration> declarations = new(memberCount);
            foreach (ValuesDictionary member in members) {
                string name = member.DatabaseObject.Name;
                if (!indices.TryAdd(name, declarations.Count)) {
                    throw new InvalidOperationException($"Project '{projectName}' declares subsystem '{name}' more than once.");
                }
                declarations.Add(new Declaration(name, member.GetValue("Dependencies", Array.Empty<string>())));
            }

            // 按声明顺序遍历子系统，按各自列出的顺序遍历依赖。
            Span<Declaration> nodes = CollectionsMarshal.AsSpan(declarations);
            List<(int Node, int NextDependency)> path = [];
            string[] order = new string[nodes.Length];
            int scheduledCount = 0;
            for (int root = 0; root < nodes.Length; root++) {
                if (nodes[root].State == VisitState.Scheduled) {
                    continue;
                }

                nodes[root].State = VisitState.Visiting;
                path.Add((root, 0));
                while (path.Count > 0) {
                    (int index, int nextDependency) = path[^1];
                    ref Declaration node = ref nodes[index];
                    if (nextDependency == node.Dependencies.Length) {
                        path.RemoveAt(path.Count - 1);
                        node.State = VisitState.Scheduled;
                        order[scheduledCount++] = node.Name;
                        continue;
                    }

                    path[^1] = (index, nextDependency + 1);
                    string dependency = node.Dependencies[nextDependency];
                    if (string.IsNullOrEmpty(dependency)) {
                        throw new InvalidOperationException(
                            $"Project '{projectName}': subsystem '{node.Name}' has an empty dependency at position {nextDependency + 1}."
                        );
                    }
                    if (!indices.TryGetValue(dependency, out int dependencyIndex)) {
                        throw new InvalidOperationException($"Project '{projectName}': subsystem '{node.Name}' requires missing subsystem '{dependency}'.");
                    }
                    ref Declaration child = ref nodes[dependencyIndex];
                    if (child.State == VisitState.Visiting) {
                        throw CreateCycleError(projectName, nodes, path, dependencyIndex);
                    }
                    if (child.State == VisitState.Unvisited) {
                        child.State = VisitState.Visiting;
                        path.Add((dependencyIndex, 0));
                    }
                }
            }
            return order;
        }

        static InvalidOperationException CreateCycleError(string projectName, ReadOnlySpan<Declaration> nodes,
            List<(int Node, int NextDependency)> path, int dependencyIndex) {
            int cycleStart = path.FindIndex(frame => frame.Node == dependencyIndex);
            string[] cycle = new string[path.Count - cycleStart + 1];
            for (int index = cycleStart; index < path.Count; index++) {
                cycle[index - cycleStart] = nodes[path[index].Node].Name;
            }
            cycle[^1] = nodes[dependencyIndex].Name;
            return new InvalidOperationException($"Project '{projectName}' has a subsystem dependency cycle: {string.Join(" -> ", cycle)}.");
        }
    }
}
