using Engine;
using Engine.Algorithms;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class AStarTest {
    [Fact]
    public void ReturnsGoalFirstAndExcludesTheStart() {
        Graph graph = new();
        graph.Add("start", "first", 2f);
        graph.Add("first", "goal", 3f);
        AStar<string> search = new(graph);
        DynamicArray<string> path = [];

        search.FindPath("start", "goal", 3, path);

        Assert.Equal(["goal", "first"], path);
        Assert.Equal(5f, search.PathCost);
        Assert.Equal(2, search.PositionsChecked);
    }

    [Fact]
    public void IgnoresStaleOpenEntryWithoutChargingExpansionBudget() {
        Graph graph = new();
        graph.Add("start", "direct", 4f);
        graph.Add("start", "shorter", 1f);
        graph.Add("shorter", "direct", 1f);
        graph.Add("direct", "goal", 4f);
        AStar<string> search = new(graph);
        DynamicArray<string> path = [];

        search.FindPath("start", "goal", 4, path);

        Assert.Equal(["goal", "direct", "shorter"], path);
        Assert.Equal(6f, search.PathCost);
        Assert.Equal(3, search.PositionsChecked);
        Assert.Equal(["start", "shorter", "direct"], graph.Expanded);
    }

    [Fact]
    public void ReopensAnExpandedPositionWhenACheaperRouteAppears() {
        Graph graph = new();
        graph.Add("start", "direct", 3f);
        graph.Add("start", "detour", 1f);
        graph.Add("detour", "direct", 1f);
        graph.Add("direct", "goal", 5f);
        graph.Estimates["detour"] = 5f;
        AStar<string> search = new(graph);
        DynamicArray<string> path = [];

        search.FindPath("start", "goal", 5, path);

        Assert.Equal(["goal", "direct", "detour"], path);
        Assert.Equal(7f, search.PathCost);
        Assert.Equal(4, search.PositionsChecked);
        Assert.Equal(["start", "direct", "detour", "direct"], graph.Expanded);
    }

    [Fact]
    public void UsesTheClosestExpandedPositionEvenWhenItHasNoNeighbors() {
        Graph graph = new();
        graph.Add("start", "far", 1f);
        graph.Add("start", "near", 3f);
        graph.Estimates["far"] = 2f;
        graph.Estimates["near"] = 1f;
        AStar<string> search = new(graph);
        DynamicArray<string> path = [];

        search.FindPath("start", "goal", 10, path);

        Assert.Equal(["near"], path);
        Assert.Equal(3f, search.PathCost);
        Assert.Equal(3, search.PositionsChecked);
    }

    [Fact]
    public void ReturnsTheExpandedPathWhenTheGoalExceedsThePositionLimit() {
        Graph graph = new();
        graph.Add("start", "first", 2f);
        graph.Add("first", "goal", 3f);
        AStar<string> search = new(graph);
        DynamicArray<string> path = [];

        search.FindPath("start", "goal", 2, path);

        Assert.Equal(["first"], path);
        Assert.Equal(2f, search.PathCost);
        Assert.Equal(2, search.PositionsChecked);
        Assert.Equal(["start", "first"], graph.Expanded);
    }

    [Fact]
    public void ExpandsEqualPrioritiesInDiscoveryOrderOnRepeatedSearches() {
        Graph graph = new();
        graph.Add("start", "first", 1f);
        graph.Add("start", "second", 1f);
        graph.Add("start", "third", 1f);
        graph.Add("first", "goal", 1f);
        graph.Add("second", "goal", 1f);
        graph.Add("third", "goal", 1f);
        AStar<string> search = new(graph);
        DynamicArray<string> path = [];

        for (int attempt = 0; attempt < 2; attempt++) {
            graph.Expanded.Clear();
            search.FindPath("start", "goal", 5, path);
            Assert.Equal(["goal", "first"], path);
            Assert.Equal(["start", "first", "second", "third"], graph.Expanded);
        }

        search.FindPath("start", "goal", 0, path);
        Assert.Empty(path);
        Assert.Equal(0f, search.PathCost);
        Assert.Equal(0, search.PositionsChecked);
    }

    [Fact]
    public void IgnoresNeighborsWithImpassableCost() {
        Graph graph = new();
        graph.Add("start", "blocked", float.PositiveInfinity);
        AStar<string> search = new(graph);
        DynamicArray<string> path = ["previous"];

        search.FindPath("start", "goal", 3, path);

        Assert.Empty(path);
        Assert.Equal(0f, search.PathCost);
        Assert.Equal(1, search.PositionsChecked);
        Assert.Equal(["start"], graph.Expanded);
    }

    sealed class Graph : IAStarWorld<string> {
        readonly Dictionary<string, List<string>> m_neighbors = [];
        readonly Dictionary<(string From, string To), float> m_costs = [];

        public Dictionary<string, float> Estimates { get; } = [];
        public List<string> Expanded { get; } = [];

        public void Add(string from, string to, float cost) {
            if (!m_neighbors.TryGetValue(from, out List<string> neighbors)) {
                neighbors = [];
                m_neighbors.Add(from, neighbors);
            }

            neighbors.Add(to);
            m_costs.Add((from, to), cost);
        }

        public float Cost(string from, string to) => m_costs[(from, to)];

        public float Heuristic(string position, string goal) => Estimates.GetValueOrDefault(position);

        public bool IsGoal(string position) => position == "goal";

        public void Neighbors(string position, DynamicArray<string> neighbors) {
            Expanded.Add(position);
            if (m_neighbors.TryGetValue(position, out List<string> positions)) {
                foreach (string neighbor in positions) {
                    neighbors.Add(neighbor);
                }
            }
        }
    }
}
