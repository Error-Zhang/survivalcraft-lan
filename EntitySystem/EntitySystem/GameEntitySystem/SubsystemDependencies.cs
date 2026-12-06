using System;
using System.Collections.Generic;
using System.Linq;
using TemplatesDatabase;

namespace GameEntitySystem {
    internal static class SubsystemDependencies {
        public static IReadOnlyList<string> GetLoadOrder(string projectName, IEnumerable<ValuesDictionary> members) {
            Dictionary<string, string[]> dependencies = members.ToDictionary(
                member => member.DatabaseObject.Name,
                member => member.GetValue("Dependencies", Array.Empty<string>()),
                StringComparer.Ordinal);
            HashSet<string> scheduled = new(StringComparer.Ordinal);
            HashSet<string> active = new(StringComparer.Ordinal);
            List<(string Name, int NextDependency)> path = [];
            List<string> order = new(dependencies.Count);

            foreach (string root in dependencies.Keys) {
                if (scheduled.Contains(root)) {
                    continue;
                }
                Push(root);
                while (path.Count > 0) {
                    (string name, int nextDependency) = path[^1];
                    string[] required = dependencies[name];
                    if (nextDependency == required.Length) {
                        path.RemoveAt(path.Count - 1);
                        active.Remove(name);
                        scheduled.Add(name);
                        order.Add(name);
                        continue;
                    }

                    path[^1] = (name, nextDependency + 1);
                    string dependency = required[nextDependency];
                    if (string.IsNullOrEmpty(dependency) || !dependencies.ContainsKey(dependency)) {
                        throw new InvalidOperationException($"Project '{projectName}': subsystem '{name}' requires missing subsystem '{dependency}'.");
                    }
                    if (active.Contains(dependency)) {
                        int cycleStart = path.FindIndex(frame => frame.Name == dependency);
                        string cycle = string.Join(" -> ", path.Skip(cycleStart).Select(frame => frame.Name).Append(dependency));
                        throw new InvalidOperationException($"Project '{projectName}' has a subsystem dependency cycle: {cycle}.");
                    }
                    if (!scheduled.Contains(dependency)) {
                        Push(dependency);
                    }
                }
            }
            return order;

            void Push(string name) {
                active.Add(name);
                path.Add((name, 0));
            }
        }
    }
}
