using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using Engine;
using TemplatesDatabase;

namespace Game {
    public static class FurniturePacksManager {
        const int PackFormatVersion = 2;
        const string DesignsFileName = "FurnitureDesigns.xml";
        const string BlockIdsKey = "BlockIds";

        public static List<string> m_furniturePackNames;

        public static ReadOnlyList<string> FurniturePackNames => new(m_furniturePackNames);

        public static string FurniturePacksDirectoryName => ModsManager.FurniturePacksDirectoryName;

        public static event Action<string> FurniturePackDeleted;

        static FurniturePacksManager() => m_furniturePackNames = [];

        public static void Initialize() {
            Storage.CreateDirectory(FurniturePacksDirectoryName);
        }

        public static string GetFileName(string name) => Storage.CombinePaths(FurniturePacksDirectoryName, name);

        public static string GetDisplayName(string name) => Storage.GetFileNameWithoutExtension(name);

        public static DateTime GetCreationDate(string name) {
            try {
                return Storage.GetFileLastWriteTime(GetFileName(name));
            }
            catch {
                return new DateTime(2000, 1, 1);
            }
        }

        public static string ImportFurniturePack(string name, Stream stream) {
            if (MarketplaceManager.IsTrialMode) {
                throw new InvalidOperationException("Cannot import furniture packs in trial mode.");
            }
            ValidateFurniturePack(stream);
            stream.Position = 0L;
            string fileNameWithoutExtension = Storage.GetFileNameWithoutExtension(name);
            name = $"{fileNameWithoutExtension}.scfpack";
            string fileName = GetFileName(name);
            int num = 0;
            while (Storage.FileExists(fileName)) {
                num++;
                if (num > 9) {
                    throw new InvalidOperationException("Duplicate name. Delete existing content with conflicting names.");
                }
                name = $"{fileNameWithoutExtension} ({num}).scfpack";
                fileName = GetFileName(name);
            }
            using (Stream destination = Storage.OpenFile(fileName, OpenFileMode.Create)) {
                stream.CopyTo(destination);
                return name;
            }
        }

        public static void ExportFurniturePack(string name, Stream stream) {
            using (Stream stream2 = Storage.OpenFile(GetFileName(name), OpenFileMode.Read)) {
                stream2.CopyTo(stream);
            }
        }

        public static string CreateFurniturePack(string name, ICollection<FurnitureDesign> designs) {
            using MemoryStream stream = new();
            WriteFurniturePack(stream, designs);
            stream.Position = 0;
            return ImportFurniturePack(name, stream);
        }

        internal static void WriteFurniturePack(Stream stream, ICollection<FurnitureDesign> designs) {
            BlockRegistrySnapshot registry = designs.FirstOrDefault()?.m_subsystemTerrain?.RuntimeServices.BlockRegistry
                ?? GameRuntimeServices.Application.BlockRegistry;
            Dictionary<int, int> packIndices = new() { [BuiltInBlocks.Air] = BuiltInBlocks.Air };
            ValuesDictionary blockIds = new() { { "0", BuiltInBlocks.AirId } };
            ValuesDictionary data = new();
            SubsystemFurnitureBlockBehavior.SaveFurnitureDesigns(data, designs, ToPackValue);
            data.SetValue(BlockIdsKey, blockIds);
            XElement root = new("FurnitureDesigns", new XAttribute("Version", PackFormatVersion));
            data.Save(root);
            using MemoryStream xml = new();
            root.Save(xml);
            xml.Position = 0;
            using ZipArchive archive = new(stream, ZipArchiveMode.Create, leaveOpen: true);
            using Stream destination = archive.CreateEntry(DesignsFileName).Open();
            xml.CopyTo(destination);

            long ToPackValue(long value) {
                int index = Terrain.ExtractContents(value);
                if (!packIndices.TryGetValue(index, out int packIndex)) {
                    string id = registry.GetBlockId(index)
                        ?? throw new InvalidDataException($"Furniture uses unregistered block index {index}.");
                    packIndex = packIndices.Count;
                    packIndices.Add(index, packIndex);
                    blockIds.SetValue(packIndex.ToString(CultureInfo.InvariantCulture), id);
                }
                return Terrain.ReplaceContents(value, packIndex);
            }
        }

        public static void DeleteFurniturePack(string name) {
            try {
                Storage.DeleteFile(GetFileName(name));
                FurniturePackDeleted?.Invoke(name);
            }
            catch (Exception e) {
                ExceptionManager.ReportExceptionToUser($"Unable to delete furniture pack \"{name}\"", e);
            }
        }

        public static void UpdateFurniturePacksList() {
            m_furniturePackNames.Clear();
            foreach (string item in Storage.ListFileNames(FurniturePacksDirectoryName)) {
                if (Storage.GetExtension(item).ToLower() == ".scfpack") {
                    m_furniturePackNames.Add(item);
                }
            }
        }

        public static List<FurnitureDesign> LoadFurniturePack(SubsystemTerrain subsystemTerrain, string name) {
            using (Stream stream = Storage.OpenFile(GetFileName(name), OpenFileMode.Read)) {
                return LoadFurniturePack(subsystemTerrain, stream);
            }
        }

        public static void ValidateFurniturePack(Stream stream) {
            LoadFurniturePack(null, stream);
        }

        public static List<FurnitureDesign> LoadFurniturePack(SubsystemTerrain subsystemTerrain, Stream stream) {
            BlockRegistrySnapshot registry = subsystemTerrain?.RuntimeServices.BlockRegistry
                ?? GameRuntimeServices.Application.BlockRegistry;
            using (ZipArchive zipArchive = new(stream, ZipArchiveMode.Read, leaveOpen: true)) {
                if (zipArchive.Entries.Count != 1 || zipArchive.Entries[0].FullName != DesignsFileName) {
                    throw new InvalidOperationException("Invalid furniture pack.");
                }
                using Stream designs = zipArchive.Entries[0].Open();
                XElement root = XElement.Load(designs);
                if (root.Name != "FurnitureDesigns" || (int?)root.Attribute("Version") != PackFormatVersion) {
                    throw new InvalidDataException("Unsupported furniture pack version. Expected a block resource ID table and 64-bit block values.");
                }
                ValuesDictionary data = new();
                data.ApplyOverrides(root);
                if (!data.TryGetValue(BlockIdsKey, out object blockIds)) {
                    throw new InvalidDataException("The furniture pack has no block resource ID table.");
                }
                Dictionary<int, string> packIds = SubsystemBlocksManager.ReadBlockIds(blockIds);
                if (!packIds.TryGetValue(BuiltInBlocks.Air, out string air) || air != BuiltInBlocks.AirId) {
                    throw new InvalidDataException("The furniture pack must map index 0 to air.");
                }
                Dictionary<int, int> worldIndices = new(packIds.Count);
                foreach ((int packIndex, string id) in packIds) {
                    int worldIndex = registry.GetBlockIndexById(id);
                    if (worldIndex < 0) {
                        throw new InvalidDataException($"Furniture pack requires unavailable block '{id}'.");
                    }
                    worldIndices.Add(packIndex, worldIndex);
                }
                data.Remove(BlockIdsKey);
                return SubsystemFurnitureBlockBehavior.LoadFurnitureDesigns(subsystemTerrain, data, ToWorldValue);

                long ToWorldValue(long value) {
                    int packIndex = Terrain.ExtractContents(value);
                    if (!worldIndices.TryGetValue(packIndex, out int worldIndex)) {
                        throw new InvalidDataException($"Furniture uses unmapped pack block index {packIndex}.");
                    }
                    return Terrain.ReplaceContents(value, worldIndex);
                }
            }
        }
    }
}
