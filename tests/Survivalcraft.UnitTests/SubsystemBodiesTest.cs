using Engine;
using Game;
using GameEntitySystem;
using Xunit;

namespace Survivalcraft.UnitTests {
    public class SubsystemBodiesTest {
        [Fact]
        public void RaycastReturnsNoHitWhenTheAreaIsEmpty() {
            SubsystemBodies bodies = new();

            BodyRaycastResult? hit = bodies.Raycast(new Vector3(0, 1, 0), new Vector3(6, 1, 0), 0f, static (_, _) => true);

            Assert.Null(hit);
        }

        [Fact]
        public void RaycastReturnsTheNearestBodyWithItsOwnMetadata() {
            SubsystemBodies bodies = new();
            ComponentBody farther = CreateBody(1, 4, 0);
            ComponentBody nearer = CreateBody(2, 2, 0);
            bodies.AddBody(farther);
            bodies.AddBody(nearer);
            Vector3 start = new(0, 1, 0);
            Vector3 end = new(6, 1, 0);

            BodyRaycastResult first = bodies.Raycast(start, end, 0f, static (_, _) => true).Value;
            BodyRaycastResult second = bodies.Raycast(start, end, 0f, static (_, _) => true).Value;

            Assert.Same(nearer, first.ComponentBody);
            Assert.Equal(1.5f, first.Distance);
            Assert.Equal(new Vector3(1.5f, 1, 0), first.HitPoint());
            Assert.NotNull(first.ValuesDictionaryForMods);
            Assert.NotNull(second.ValuesDictionaryForMods);
            Assert.NotSame(first.ValuesDictionaryForMods, second.ValuesDictionaryForMods);
        }

        [Fact]
        public void ReentrantRaycastDoesNotReplaceOuterCandidates() {
            SubsystemBodies bodies = new();
            ComponentBody first = CreateBody(1, 2, 0);
            ComponentBody second = CreateBody(2, 4, 0);
            ComponentBody inner = CreateBody(3, 2, 40);
            bodies.AddBody(first);
            bodies.AddBody(second);
            bodies.AddBody(inner);

            BodyRaycastResult? nestedHit = null;
            BodyRaycastResult? outerHit = bodies.Raycast(new Vector3(0, 1, 0), new Vector3(6, 1, 0), 0f, (body, _) => {
                if (body != first) {
                    return true;
                }

                nestedHit = bodies.Raycast(new Vector3(0, 1, 40), new Vector3(6, 1, 40), 0f, static (_, _) => true);
                return false;
            });

            Assert.NotNull(nestedHit);
            Assert.Same(inner, nestedHit.Value.ComponentBody);
            Assert.NotNull(outerHit);
            Assert.Same(second, outerHit.Value.ComponentBody);
            Assert.Equal(3.5f, outerHit.Value.Distance);
        }

        [Fact]
        public void RaycastDuringBodyUpdateDoesNotReplaceUpdateCandidates() {
            RaycastingBodies bodies = new();
            ComponentBody first = CreateBody(1, 2, 0);
            ComponentBody second = CreateBody(2, 4, 40);
            bodies.AddBody(first);
            bodies.AddBody(second);

            bodies.Update(0f);

            Assert.Equal(new[] { first, second }, bodies.UpdatedBodies);
        }

        [Fact]
        public void RemovingABodyDuringUpdateKeepsRemainingBodiesIndexed() {
            var bodies = new CallbackBodies();
            ComponentBody first = CreateBody(1, 2, 0);
            ComponentBody removed = CreateBody(2, 4, 40);
            ComponentBody last = CreateBody(3, 20, 0);
            bodies.AddBody(first);
            bodies.AddBody(removed);
            bodies.AddBody(last);
            bodies.BeforeBodyUpdate = body => {
                if (body == first) {
                    bodies.RemoveBody(removed);
                }
            };

            bodies.Update(0f);

            Assert.Equal(new[] { first, last }, bodies.Bodies);
            Assert.False(bodies.m_componentBodiesByArea.ContainsKey(new Point2(0, 5)));
        }

        [Fact]
        public void RemovingABodyFromAPositionListenerIgnoresThePendingIndexNotification() {
            SubsystemBodies bodies = new();
            ComponentBody removed = CreateBody(1, 2, 0);
            removed.PositionChanged += _ => bodies.RemoveBody(removed);
            bodies.AddBody(removed);

            removed.Position = new Vector3(20, 0, 0);

            Assert.Empty(bodies.Bodies);
            Assert.Empty(bodies.m_componentBodiesByArea);
        }

        [Fact]
        public void MovingAndRemovingBodiesDropsEmptyAreasAndKeepsOrdering() {
            SubsystemBodies bodies = new();
            ComponentBody first = CreateBody(1, -1, -1);
            ComponentBody second = CreateBody(2, -2, -2);
            bodies.AddBody(second);
            bodies.AddBody(first);
            DynamicArray<ComponentBody> result = [];
            bodies.FindBodiesInArea(new Vector2(7), new Vector2(-9), result);
            Assert.Equal(new[] { first, second }, result);

            second.Position = new Vector3(9, 0, -1);
            Assert.Equal(2, bodies.m_componentBodiesByArea.Count);
            first.Position = new Vector3(10, 0, -2);
            Assert.False(bodies.m_componentBodiesByArea.ContainsKey(new Point2(-1, -1)));

            result.Clear();
            bodies.FindBodiesAroundPoint(new Vector2(10, -1), 1f, result);
            Assert.Equal(new[] { first, second }, result);
            bodies.RemoveBody(first);
            bodies.RemoveBody(second);
            Assert.Empty(bodies.m_componentBodiesByArea);
            Assert.Empty(bodies.Bodies);
        }

        [Fact]
        public void AreaQueryMatchesArraySortForBodiesWithEqualEntityIds() {
            SubsystemBodies bodies = new();
            ComponentBody[] expected = new ComponentBody[43];
            for (int index = 0; index < expected.Length; index++) {
                ComponentBody body = CreateBody((index * 23) % 7, 5, 5);
                expected[index] = body;
                bodies.AddBody(body);
            }
            Array.Sort(expected, Comparer<ComponentBody>.Create((first, second) => first.Entity.Id.CompareTo(second.Entity.Id)));

            DynamicArray<ComponentBody> result = [];
            bodies.FindBodiesAroundPoint(new Vector2(5), 1f, result);

            Assert.Equal(expected, result);
        }

        static ComponentBody CreateBody(int id, float x, float z) => new TestBody {
            m_entity = new Entity { Id = id },
            Position = new Vector3(x, 0, z)
        };

        private sealed class TestBody : ComponentBody {
            public override BoundingBox BoundingBox => new(Position + new Vector3(-0.5f, 0f, -0.5f), Position + new Vector3(0.5f, 2f, 0.5f));
        }

        private sealed class RaycastingBodies : SubsystemBodies {
            public readonly List<ComponentBody> UpdatedBodies = [];

            public override void UpdateBody(ComponentBody body) {
                UpdatedBodies.Add(body);
                Raycast(new Vector3(0, 1, 0), new Vector3(6, 1, 0), 0f, static (_, _) => true);
                base.UpdateBody(body);
            }
        }

        private sealed class CallbackBodies : SubsystemBodies {
            public Action<ComponentBody> BeforeBodyUpdate { get; set; }

            public override void UpdateBody(ComponentBody body) {
                BeforeBodyUpdate?.Invoke(body);
                base.UpdateBody(body);
            }
        }
    }
}
