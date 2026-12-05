using System.Globalization;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Game;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;
using YamlDotNet.RepresentationModel;

const int TileSize = 32;
const int BuiltInSlotCount = 256;
const string AtlasPath = "Assets/Textures/Blocks/BlockAtlas.webp";
const string LayoutPath = "Assets/Textures/Blocks/BlockAtlas.json";
const string AnimationConfig = "Blocks/000-AnimationRegions.yml";

if (args.Length < 3) {
    Console.Error.WriteLine("Usage: BlockTextureBuilder <content directory> <built-in texture directory> <content zip> [mod texture directory ...]");
    return 1;
}

try {
    string[] modPaths = args.Length == 5 && args[3] == "--mod-sources"
        ? args[4].Split(';', StringSplitOptions.RemoveEmptyEntries)
        : args[3..];
    Pack(args[0], args[1], args[2], modPaths);
    return 0;
}
catch (Exception exception) {
    Console.Error.WriteLine(exception.Message);
    return 1;
}

static void Pack(string contentPath, string texturePath, string archivePath, string[] modPaths) {
    string assetsPath = Path.Combine(contentPath, "Assets");
    string configPath = Path.Combine(contentPath, "Config");
    string uiPath = Path.Combine(configPath, "UI");
    Dictionary<string, int> names = new(StringComparer.Ordinal);
    Dictionary<int, string> sources = new();
    List<string> namedPaths = new();
    Regex builtInFileName = new(@"\A(?<slot>[0-9]{3})-(?<name>[a-z][a-z0-9_]*)\.png\z", RegexOptions.CultureInvariant);
    Regex namedFileName = new(@"\A[a-z][a-z0-9_]*\.png\z", RegexOptions.CultureInvariant);
    foreach (string path in Directory.EnumerateFiles(texturePath, "*.png").Order(StringComparer.Ordinal)) {
        string fileName = Path.GetFileName(path);
        if (namedFileName.IsMatch(fileName)) {
            namedPaths.Add(path);
            continue;
        }
        Match match = builtInFileName.Match(fileName);
        if (!match.Success || !TryParseSlot(match.Groups["slot"].Value, out int slot)) {
            throw new InvalidDataException($"{path}: expected texture_id.png or a file like 002-dirt_tile.png for an existing slot.");
        }
        AddName(names, match.Groups["name"].Value, slot, path);
        AddSource(sources, slot, path);
    }

    if (!names.TryGetValue("placeholder_tile", out int placeholderSlot)) {
        throw new InvalidDataException($"{texturePath}: missing placeholder_tile source texture.");
    }
    int nextSlot = BuiltInSlotCount;
    foreach (string path in namedPaths.Concat(modPaths.SelectMany(directory => Directory.EnumerateFiles(directory, "*.png")))
        .OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal).ThenBy(path => path, StringComparer.Ordinal)) {
        if (!namedFileName.IsMatch(Path.GetFileName(path))) {
            throw new InvalidDataException($"{path}: expected a lowercase texture ID followed by .png.");
        }
        int slot = nextSlot++;
        AddName(names, Path.GetFileNameWithoutExtension(path), slot, path);
        AddSource(sources, slot, path);
    }

    string animationPath = Path.GetFullPath(Path.Combine(configPath, AnimationConfig));
    Dictionary<string, int[][]> animationRegions = ReadAnimationRegions(animationPath, names, sources, ref nextSlot);
    foreach (string path in Directory.EnumerateFiles(Path.Combine(configPath, "Blocks"), "*.yml", SearchOption.AllDirectories)) {
        if (!Path.GetFileName(path).StartsWith("000-", StringComparison.Ordinal)) {
            ValidateBlockTextures(path, names, animationRegions);
        }
    }
    HashSet<int> animated = animationRegions.Values.SelectMany(region => region).SelectMany(row => row).ToHashSet();
    int[] locations = new int[nextSlot];
    Dictionary<string, Rgba32[]> pixels = new(StringComparer.Ordinal);
    Dictionary<string, string> pixelHashes = new(StringComparer.Ordinal);
    foreach (string path in sources.Values.Distinct(StringComparer.Ordinal)) {
        using Image<Rgba32> tile = Image.Load<Rgba32>(path);
        if (tile.Width != TileSize || tile.Height != TileSize) {
            throw new InvalidDataException($"{path}: expected a {TileSize}x{TileSize} tile.");
        }
        Rgba32[] rgba = new Rgba32[TileSize * TileSize];
        tile.CopyPixelDataTo(rgba);
        pixels.Add(path, rgba);
        pixelHashes.Add(path, Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes(rgba.AsSpan()))));
    }
    var staticTiles = sources.OrderBy(pair => pair.Key).Where(pair => !animated.Contains(pair.Key))
        .GroupBy(pair => pixelHashes[pair.Value], StringComparer.Ordinal).ToArray();
    int tileCount = animated.Count + staticTiles.Length;
    // Prefer a full rectangle. Extend the last tile at the edge when the count has no usable factors.
    int minimumColumns = animationRegions.Values.Sum(region => region[0].Length);
    int minimumRows = animationRegions.Values.Max(region => region.Length);
    int columns = Enumerable.Range(minimumColumns, Math.Max(0, Math.Min(tileCount / minimumRows, 256) - minimumColumns + 1))
        .Where(count => (tileCount + count - 1) / count <= 256)
        .OrderBy(count => (tileCount + count - 1) / count * count - tileCount)
        .ThenBy(count => Math.Abs(count - (tileCount + count - 1) / count))
        .ThenByDescending(count => count)
        .FirstOrDefault();
    if (columns == 0) {
        throw new InvalidDataException($"Too many block textures ({tileCount}) for one 8192脳8192 atlas.");
    }
    int rows = (tileCount + columns - 1) / columns;
    string[] cells = new string[columns * rows];
    int regionColumn = 0;
    foreach (int[][] region in animationRegions.Values) {
        int width = region[0].Length;
        for (int y = 0; y < region.Length; y++) {
            for (int x = 0; x < width; x++) {
                int slot = region[y][x];
                int cell = regionColumn + x + y * columns;
                locations[slot] = cell;
                cells[cell] = sources[slot];
            }
        }
        regionColumn += width;
    }
    int nextCell = 0;
    foreach (var tile in staticTiles) {
        while (cells[nextCell] != null) {
            nextCell++;
        }
        cells[nextCell] = tile.First().Value;
        foreach ((int slot, _) in tile) {
            locations[slot] = nextCell;
        }
    }
    for (int cell = nextCell + 1; cell < cells.Length; cell++) {
        cells[cell] ??= cells[nextCell];
    }
    // Model UVs still address the original numbered grid. Empty positions share one tile.
    for (int slot = 0; slot < BuiltInSlotCount; slot++) {
        if (!sources.ContainsKey(slot)) {
            locations[slot] = locations[placeholderSlot];
        }
    }

    using Image<Rgba32> atlas = new(columns * TileSize, rows * TileSize);
    foreach (var tileCells in Enumerable.Range(0, cells.Length).GroupBy(cell => cells[cell], StringComparer.Ordinal)) {
        Rgba32[] tile = pixels[tileCells.Key];
        foreach (int cell in tileCells) {
            int left = cell % columns * TileSize;
            int top = cell / columns * TileSize;
            for (int y = 0; y < TileSize; y++) {
                for (int x = 0; x < TileSize; x++) {
                    atlas[left + x, top + y] = tile[y * TileSize + x];
                }
            }
        }
    }

    archivePath = Path.GetFullPath(archivePath);
    string temporaryPath = archivePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
    try {
        using (ZipArchive archive = ZipFile.Open(temporaryPath, ZipArchiveMode.Create)) {
            HashSet<string> entries = new(StringComparer.Ordinal) { AtlasPath, LayoutPath, "Assets/Textures/Blocks.webp" };
            AddContentFiles(archive, entries, assetsPath, ["icon.webp"], excludedDirectory: texturePath);
            AddContentFiles(archive, entries, configPath, ["modinfo.json", "modinfo-scheme.json"], excludedDirectory: uiPath,
                excludedFile: AnimationConfig);
            AddContentFiles(archive, entries, uiPath, []);
            using (Stream destination = archive.CreateEntry(AtlasPath).Open()) {
                atlas.SaveAsWebp(destination, new WebpEncoder {
                    FileFormat = WebpFileFormatType.Lossless,
                    TransparentColorMode = WebpTransparentColorMode.Preserve
                });
            }
            using (Stream destination = archive.CreateEntry(LayoutPath).Open()) {
                JsonSerializer.Serialize(destination, new { Columns = columns, Rows = rows, TileSize, Slots = locations, Names = names, Animations = animationRegions });
            }
        }
        File.Move(temporaryPath, archivePath, overwrite: true);
    }
    finally {
        File.Delete(temporaryPath);
    }
}

static void AddContentFiles(ZipArchive archive, HashSet<string> entries, string directory, string[] packageRootFiles,
    string? excludedDirectory = null, string? excludedFile = null) {
    // Both source folders publish into the game's shared resource namespace.
    string? excludedPrefix = excludedDirectory == null
        ? null
        : Path.GetRelativePath(directory, excludedDirectory).Replace(Path.DirectorySeparatorChar, '/') + "/";
    foreach (string path in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)) {
        string relativePath = Path.GetRelativePath(directory, path).Replace(Path.DirectorySeparatorChar, '/');
        if (relativePath == excludedFile || Path.GetFileName(path).Equals("README.md", StringComparison.OrdinalIgnoreCase)
            || (excludedPrefix != null && relativePath.StartsWith(excludedPrefix, StringComparison.Ordinal))) {
            continue;
        }
        string entryName = packageRootFiles.Contains(relativePath, StringComparer.Ordinal) ? relativePath : $"Assets/{relativePath}";
        if (!entries.Add(entryName)) {
            throw new InvalidDataException($"{path}: duplicate or reserved package path '{entryName}'.");
        }
        archive.CreateEntryFromFile(path, entryName);
    }
}

static Dictionary<string, int[][]> ReadAnimationRegions(string path, Dictionary<string, int> names,
    Dictionary<int, string> sources, ref int nextSlot) {
    using StreamReader reader = File.OpenText(path);
    YamlStream document = ReadYaml(reader, path);
    Dictionary<string, int[][]> regions = new(StringComparer.Ordinal);
    HashSet<int> assigned = [];
    foreach ((YamlNode key, YamlNode definition) in ((YamlMappingNode)document.Documents[0].RootNode).Children) {
        if (key is not YamlScalarNode { Value: "Magma" or "Water" or "Fire" } kind) {
            throw new InvalidDataException($"{path}: unknown animation '{key}'.");
        }
        string name = kind.Value!;
        if (name == "Fire") {
            if (definition is not YamlMappingNode { Children.Count: 2 } fire
                || !fire.Children.TryGetValue(new YamlScalarNode("Id"), out YamlNode? idNode)
                || idNode is not YamlScalarNode { Value: string fireId }
                || !Regex.IsMatch(fireId, @"\A[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant)
                || !fire.Children.TryGetValue(new YamlScalarNode("Texture"), out YamlNode? textureNode)
                || textureNode is not YamlScalarNode { Value: string textureId }
                || !names.TryGetValue(textureId, out int sourceSlot)) {
                throw new InvalidDataException($"{path}: Fire requires an Id and the ID of an existing Texture.");
            }
            AddName(names, fireId, nextSlot, path);
            int[][] fireRegion = new int[3][];
            for (int y = 0; y < fireRegion.Length; y++) {
                int frame = nextSlot++;
                AddSource(sources, frame, sources[sourceSlot]);
                fireRegion[y] = [frame];
            }
            regions.Add(name, fireRegion);
            continue;
        }
        if (definition is not YamlSequenceNode rows || rows.Children.Count != 3) {
            throw new InvalidDataException($"{path}: expected three rows for '{key}'.");
        }
        const int width = 3;
        int[][] region = new int[3][];
        for (int y = 0; y < region.Length; y++) {
            if (rows.Children[y] is not YamlSequenceNode row || row.Children.Count != width) {
                throw new InvalidDataException($"{path}: '{name}' expects {width} textures per row.");
            }
            region[y] = new int[width];
            for (int x = 0; x < width; x++) {
                if (row.Children[x] is not YamlScalarNode { Value: string id } || !names.TryGetValue(id, out int slot)) {
                    throw new InvalidDataException($"{path}: unknown texture '{row.Children[x]}' in '{name}'.");
                }
                if (!assigned.Add(slot)) {
                    throw new InvalidDataException($"{path}: texture '{id}' is assigned to more than one animation cell.");
                }
                region[y][x] = slot;
            }
        }
        regions.Add(name, region);
    }
    if (regions.Count != 3) {
        throw new InvalidDataException($"{path}: define Magma, Water and Fire.");
    }
    return regions;
}

static void ValidateBlockTextures(string path, Dictionary<string, int> names, Dictionary<string, int[][]> regions) {
    using StreamReader reader = File.OpenText(path);
    YamlStream document = ReadYaml(reader, path);
    YamlScalarNode appearanceKey = new("Appearance");
    foreach ((YamlNode blockId, YamlNode definition) in ((YamlMappingNode)document.Documents[0].RootNode).Children) {
        if (definition is not YamlMappingNode fields) {
            continue;
        }

        string location = $"{path} ({blockId})";
        string? animation = (blockId as YamlScalarNode)?.Value switch {
            "water" => "Water",
            "magma" => "Magma",
            "fire" => "Fire",
            _ => null
        };
        if (!fields.Children.TryGetValue(appearanceKey, out YamlNode? appearanceNode)
            || appearanceNode is not YamlMappingNode appearance) {
            if (animation != null) {
                throw new InvalidDataException($"{location}: missing Appearance for the '{animation}' animation.");
            }
            continue;
        }
        if (fields.Children.TryGetValue(new YamlScalarNode("EggTypes"), out YamlNode? eggTypes)) {
            ValidateEggTypes(eggTypes, names, location);
        }
        if (animation != null) {
            int anchor = animation == "Fire" ? regions[animation][0][0] : regions[animation][1][1];
            appearance.Children.TryGetValue(new YamlScalarNode("Texture"), out YamlNode? texture);
            if (texture is not YamlScalarNode { Value: string id } || !names.TryGetValue(id, out int slot) || slot != anchor) {
                throw new InvalidDataException($"{location}: Texture must match the anchor in the '{animation}' animation region.");
            }
        }
        foreach ((YamlNode key, YamlNode value) in appearance.Children) {
            if (key is not YamlScalarNode { Value: string field }) {
                throw new InvalidDataException($"{location}: expected a block appearance field.");
            }
            if (BlockTextureFields.IsSlotField(field)) {
                throw new InvalidDataException($"{location}: use a texture ID instead of '{field}'.");
            }
            if (BlockTextureFields.IsTextureField(field)) {
                foreach (BlockTextureBinding binding in BlockTextureFields.Read(field, value)) {
                    if (!names.ContainsKey(binding.Id)) {
                        throw new InvalidDataException($"{location}: unknown texture '{binding.Id}'.");
                    }
                }
            }
        }
    }
}

static void ValidateEggTypes(YamlNode node, Dictionary<string, int> names, string location) {
    if (node is not YamlSequenceNode sequence || sequence.Children.Count == 0) {
        throw new InvalidDataException($"{location}: EggTypes must be a non-empty sequence.");
    }
    HashSet<int> ids = [];
    foreach (YamlNode item in sequence.Children) {
        if (item is not YamlMappingNode fields
            || !fields.Children.TryGetValue(new YamlScalarNode("Id"), out YamlNode? idNode)
            || idNode is not YamlScalarNode { Value: string idText }
            || !int.TryParse(idText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id)
            || id < 0 || id > 4095
            || !ids.Add(id)) {
            throw new InvalidDataException($"{location}: EggTypes contains an invalid or duplicate Id.");
        }
        if (!fields.Children.TryGetValue(new YamlScalarNode("Texture"), out YamlNode? texture)
            || texture is not YamlScalarNode { Value: string textureId }
            || !names.ContainsKey(textureId)) {
            throw new InvalidDataException($"{location}: EggTypes entry {id} references an unknown texture.");
        }
    }
}

static YamlStream ReadYaml(TextReader reader, string path) {
    YamlStream document = new();
    document.Load(reader);
    if (document.Documents.Count != 1 || document.Documents[0].RootNode is not YamlMappingNode) {
        throw new InvalidDataException($"{path}: expected one YAML mapping.");
    }
    return document;
}

static bool TryParseSlot(string value, out int slot) =>
    int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out slot) && slot >= 0 && slot < BuiltInSlotCount;

static void AddSource(Dictionary<int, string> sources, int slot, string path) {
    if (!sources.TryAdd(slot, path)) {
        throw new InvalidDataException($"Texture slot {slot:000} is assigned to both '{sources[slot]}' and '{path}'.");
    }
}

static void AddName(Dictionary<string, int> names, string name, int slot, string path) {
    if (!names.TryAdd(name, slot)) {
        throw new InvalidDataException($"{path}: duplicate texture ID '{name}'.");
    }
}
