using Engine;

namespace Game {
    internal static class BlockIndexAllocator {
        internal static BlockRegistration[] Assign(IReadOnlyList<BlockRegistration> registrations,
            IReadOnlyDictionary<string, BlockRegistration> byId,
            IReadOnlyDictionary<int, string> savedIds,
            bool useHostTable) {
            BlockRegistration[] byIndex = new BlockRegistration[Terrain.ContentsMask + 1];

            // 存档编号优先。联机客户端必须完整采用主机的编号表。
            if (savedIds != null) {
                foreach ((int index, string resourceId) in savedIds) {
                    if (!byId.TryGetValue(resourceId, out BlockRegistration registration)) {
                        throw new InvalidDataException($"World block index {index} requires missing resource ID '{resourceId}'.");
                    }
                    Reserve(registration, index);
                }
                if (useHostTable) {
                    string[] extraIds = registrations.Where(registration => registration.Block.BlockIndex < 0)
                        .Select(registration => registration.ResourceId).Order(StringComparer.Ordinal).ToArray();
                    if (extraIds.Length > 0) {
                        throw new InvalidDataException($"Client has block IDs outside the host's world table: {string.Join(", ", extraIds)}.");
                    }
                    return byIndex;
                }
            }

            if (byId.TryGetValue(BuiltInBlocks.AirId, out BlockRegistration air) && air.Block.BlockIndex < 0) {
                Reserve(air, BuiltInBlocks.Air);
            }

            foreach (BlockRegistration registration in registrations) {
                int requestedIndex = registration.OriginalIndex;
                if (registration.Block.BlockIndex >= 0 || !registration.RequestsFixedIndex || requestedIndex < 0) {
                    continue;
                }
                if (requestedIndex >= byIndex.Length) {
                    throw new InvalidDataException($"Block '{registration.ResourceId}' declares index {requestedIndex} outside the terrain format.");
                }
                if (byIndex[requestedIndex] is BlockRegistration occupant) {
                    Log.Warning($"Block index {requestedIndex} is occupied by '{occupant.ResourceId}'. '{registration.ResourceId}' will get a dynamic index.");
                    continue;
                }
                Reserve(registration, requestedIndex);
            }

            int freeIndex = BuiltInBlocks.Air + 1;
            var unassigned = registrations.Where(registration => registration.Block.BlockIndex < 0)
                .OrderBy(registration => registration.PackageName, StringComparer.Ordinal)
                .ThenBy(registration => registration.OriginalIndex)
                .ThenBy(registration => registration.ResourceId, StringComparer.Ordinal);
            foreach (BlockRegistration registration in unassigned) {
                while (freeIndex < byIndex.Length && byIndex[freeIndex] != null) {
                    freeIndex++;
                }
                if (freeIndex == byIndex.Length) {
                    throw new InvalidDataException($"No block index is available for '{registration.ResourceId}'.");
                }
                Reserve(registration, freeIndex);
            }
            return byIndex;

            void Reserve(BlockRegistration registration, int index) {
                if ((uint)index >= byIndex.Length
                    || (index == BuiltInBlocks.Air) != (registration.ResourceId == BuiltInBlocks.AirId)
                    || (index == BuiltInBlocks.Air && registration.Block is not AirBlock)) {
                    throw new InvalidDataException($"Invalid index {index} for block '{registration.ResourceId}'.");
                }
                if (registration.Block.BlockIndex >= 0) {
                    throw new InvalidDataException($"Block '{registration.ResourceId}' has more than one saved index.");
                }
                if (byIndex[index] is BlockRegistration occupant) {
                    throw new InvalidDataException($"Block index {index} is shared by '{occupant.ResourceId}' and '{registration.ResourceId}'.");
                }
                registration.Block.BlockIndex = index;
                byIndex[index] = registration;
            }
        }
    }
}
