using System.Globalization;
using Engine;
using Engine.Serialization;
using TemplatesDatabase;

namespace Game;

public partial class SubsystemSpawn {
    void LoadSpawnChunks(ValuesDictionary values) {
        foreach ((string key, object value) in values.GetValue<ValuesDictionary>("Chunks")) {
            ValuesDictionary record = (ValuesDictionary)value;
            SpawnChunk chunk = new() {
                Point = HumanReadableConverter.ConvertFromString<Point2>(key),
                IsSpawned = record.GetValue<bool>("IsSpawned"),
                LastVisitedTime = record.GetValue<double>("LastVisitedTime")
            };
            switch (record.GetValue<object>("SpawnsData", null)) {
                case ValuesDictionary entities:
                    foreach (object entity in entities.Values) {
                        chunk.SpawnsData.Add(ReadSpawnRecord((ValuesDictionary)entity));
                    }
                    break;
                case string packed:
                    ReadPackedSpawnRecords(packed, chunk.SpawnsData);
                    break;
            }
            m_chunks.Add(chunk.Point, chunk);
        }
    }

    public override void Save(ValuesDictionary values) {
        ValuesDictionary chunks = new();
        values.SetValue("Chunks", chunks);
        foreach (SpawnChunk chunk in m_chunks.Values) {
            if (chunk.LastVisitedTime is not double lastVisit) {
                continue;
            }

            ValuesDictionary record = new();
            record.SetValue("IsSpawned", chunk.IsSpawned);
            record.SetValue("LastVisitedTime", lastVisit);
            if (chunk.SpawnsData.Count != 0) {
                ValuesDictionary entities = new();
                entities.EnsureCapacity(chunk.SpawnsData.Count);
                for (int index = 0; index < chunk.SpawnsData.Count; index++) {
                    entities.Add(index.ToString(CultureInfo.InvariantCulture), WriteSpawnRecord(chunk.SpawnsData[index]));
                }
                record.SetValue("SpawnsData", entities);
            }
            chunks.Add(HumanReadableConverter.ConvertToString(chunk.Point), record);
        }
    }

    static SpawnEntityData ReadSpawnRecord(ValuesDictionary record) => new() {
        TemplateName = record.GetValue<string>("n"),
        Position = record.GetValue<Vector3>("p"),
        ConstantSpawn = record.GetValue<bool>("c"),
        Data = record.GetValue<string>("d", string.Empty),
        EntityId = record.GetValue("id", 0)
    };

    static ValuesDictionary WriteSpawnRecord(SpawnEntityData data) {
        ValuesDictionary record = new();
        record.SetValue("n", data.TemplateName);
        record.SetValue("p", data.Position);
        record.SetValue("c", data.ConstantSpawn);
        record.SetValue("id", data.EntityId);
        if (!string.IsNullOrEmpty(data.Data)) {
            record.SetValue("d", data.Data);
        }
        return record;
    }

    static void ReadPackedSpawnRecords(string packed, List<SpawnEntityData> destination) {
        // 已有世界的文本记录在载入后会随下次保存改写为结构化字段。
        foreach (string entry in packed.Split(';', StringSplitOptions.RemoveEmptyEntries)) {
            string[] fields = entry.Split(',');
            if (fields.Length < 4) {
                throw new InvalidOperationException("Invalid spawn data string.");
            }
            destination.Add(new SpawnEntityData {
                TemplateName = fields[0],
                Position = new Vector3(
                    float.Parse(fields[1], CultureInfo.InvariantCulture),
                    float.Parse(fields[2], CultureInfo.InvariantCulture),
                    float.Parse(fields[3], CultureInfo.InvariantCulture)),
                ConstantSpawn = fields.Length >= 5 && bool.Parse(fields[4]),
                Data = fields.Length >= 6 ? fields[5] : string.Empty,
                EntityId = fields.Length >= 7 ? int.Parse(fields[6], CultureInfo.InvariantCulture) : 0
            });
        }
    }
}
