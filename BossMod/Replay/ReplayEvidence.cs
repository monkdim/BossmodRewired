using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace BossMod;

// A replay-compatible combat event stream. Summaries are indexes, not substitutes for this evidence.
public static class ReplayEvidence
{
    public const int Schema = 1;
    public const int ChunkBytes = 2 * 1024 * 1024;
    public sealed record Artifact(string ReplayPath, string ManifestPath, string[] UploadPaths, string Sha256, long Bytes, int Operations, string RepositoryPath);
    public static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static bool Includes(WorldState.Operation op) => op is ActorState.Operation
        or PartyState.OpModify or PartyState.OpLimitBreakChange
        or WaymarkState.OpWaymarkChange or WaymarkState.OpSignChange
        or WorldState.OpFrameStart or WorldState.OpZoneChange or WorldState.OpDirectorUpdate
        or WorldState.OpMapEffect or WorldState.OpLegacyMapEffect or WorldState.OpPvPArea
        || op.GetType().DeclaringType == typeof(DeepDungeonState)
        || op.GetType().DeclaringType == typeof(ClientState) && op is not (ClientState.OpInventoryChange or ClientState.OpClassJobLevelsChange);

    public static Artifact Write(Replay replay, string directory, string boss, ushort zone, IReadOnlyDictionary<ulong, PartyRolesConfig.Assignment>? roles = null)
    {
        if (replay.Ops.Count == 0)
            throw new InvalidDataException("Cannot export evidence from an empty replay");
        Directory.CreateDirectory(directory);
        var temp = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
        var counts = new SortedDictionary<string, int>();
        var excluded = new SortedDictionary<string, int>();
        var roleMap = new SortedDictionary<ulong, string>();
        var operations = 0;
        try
        {
            using (var file = File.Create(temp))
            {
                file.Write("BLCB"u8);
                using var compressed = new BrotliStream(file, CompressionLevel.Optimal);
                using var output = new EvidenceOutput(new ReplayRecorder.BinaryOutput(compressed));
                output.Header(replay.GameVersion);
                output.EmitFourCC("VER "u8).Emit(ReplayRecorder.Version).Emit(replay.QPF).Emit(replay.GameVersion).Emit(replay.Ops[0].Timestamp.Ticks);
                foreach (var op in replay.Ops)
                {
                    var key = op.GetType().DeclaringType!.Name + "." + op.GetType().Name;
                    if (!Includes(op))
                    {
                        excluded[key] = excluded.GetValueOrDefault(key) + 1;
                        continue;
                    }
                    output.StartEntry(op.Timestamp);
                    if (op is ActorState.OpCreate create)
                    {
                        output.AllowName("Actor " + output.ActorID(create.InstanceID));
                        new ActorState.OpCreate(create.InstanceID, create.OID, create.SpawnIndex, create.LayoutID,
                            "Actor " + output.ActorID(create.InstanceID), create.NameID, create.Type, create.Class, create.Level,
                            create.PosRot, create.HitboxRadius, create.HPMP, create.IsTargetable, create.IsAlly, create.OwnerID, create.FateID, create.Renderflags).Write(output);
                    }
                    else if (op is ActorState.OpRename rename)
                    {
                        output.AllowName("Actor " + output.ActorID(rename.InstanceID));
                        new ActorState.OpRename(rename.InstanceID, "Actor " + output.ActorID(rename.InstanceID), rename.NameID).Write(output);
                    }
                    else if (op is PartyState.OpModify party)
                    {
                        var cid = output.ContentID(party.Member.ContentId);
                        output.EmitFourCC("PAR "u8).Emit(party.Slot).Emit(cid).EmitActor(party.Member.InstanceId).Emit(party.Member.InCutscene);
                        if (cid != 0 && roles != null && roles.TryGetValue(party.Member.ContentId, out var role))
                            roleMap[cid] = role.ToString();
                    }
                    else
                        op.Write(output);
                    output.EndEntry();
                    counts[key] = counts.GetValueOrDefault(key) + 1;
                    ++operations;
                }
            }
            var bytes = new FileInfo(temp).Length;
            string hash;
            using (var input = File.OpenRead(temp))
                hash = Convert.ToHexStringLower(SHA256.HashData(input));
            var folder = Path.Combine(directory, hash);
            Directory.CreateDirectory(folder);
            var replayPath = Path.Combine(folder, "combat.log");
            File.Move(temp, replayPath, true);
            var paths = new List<string>();
            var parts = new List<object>();
            var count = checked((int)((bytes + ChunkBytes - 1) / ChunkBytes));
            if (count > 512)
                throw new InvalidDataException("Combat evidence exceeds 512 upload parts; full replay retained locally");
            using (var input = File.OpenRead(replayPath))
            {
                var buffer = new byte[ChunkBytes];
                for (var index = 0; index < count; ++index)
                {
                    var length = input.ReadAtLeast(buffer, (int)Math.Min(ChunkBytes, bytes - input.Position));
                    var data = buffer.AsSpan(0, length);
                    var partHash = Convert.ToHexStringLower(SHA256.HashData(data));
                    var name = $"part-{index:D5}-{partHash}.json";
                    var path = Path.Combine(folder, name);
                    WriteJson(path, new { schema = 5, boss, zone, evidence = new { schema = Schema, kind = "part", id = hash, index, count, bytes = length, sha256 = partHash }, data = Convert.ToBase64String(data), samples = Array.Empty<object>() });
                    paths.Add(path);
                    parts.Add(new { index, file = name, bytes = length, sha256 = partHash });
                }
            }
            var manifest = Path.Combine(folder, "manifest.json");
            WriteJson(manifest, new { schema = 5, boss, zone, evidence = new { schema = Schema, kind = "manifest", id = hash, bytes, count, format = "bossmod-brotli-replay", replayVersion = ReplayRecorder.Version,
                firstTimestamp = replay.Ops[0].Timestamp, lastTimestamp = replay.Ops[^1].Timestamp, operations, operationCounts = counts, excludedOperations = excluded,
                roleAssignmentsAtExport = roleMap, parts }, samples = Array.Empty<object>() });
            paths.Add(manifest); // Publish the manifest only after every part has been acknowledged.
            return new(replayPath, manifest, paths.ToArray(), hash, bytes, operations, $"data/evidence/zone-{zone}/{hash}/manifest.json");
        }
        finally
        {
            if (File.Exists(temp))
                File.Delete(temp);
        }
    }

    private static void WriteJson(string path, object value)
    {
        var temporary = path + ".tmp";
        File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(value, JsonOptions));
        File.Move(temporary, path, true);
    }

    // Forward the existing binary format while replacing every typed actor/content reference.
    // Unexpected strings fail closed rather than leaking future free-text fields.
    private sealed class EvidenceOutput(ReplayRecorder.Output inner) : ReplayRecorder.Output
    {
        private readonly Dictionary<ulong, ulong> _actors = [];
        private readonly Dictionary<ulong, ulong> _content = [];
        private string? _allowedString;
        public void Header(string game) => _allowedString = game;
        public void AllowName(string name) => _allowedString = name;
        public ulong ActorID(ulong id) => id is 0 or 0xE0000000 ? id : Map(_actors, id, 0x10000000);
        public ulong ContentID(ulong id) => id == 0 ? 0 : Map(_content, id, 0x100000000);
        private static ulong Map(Dictionary<ulong, ulong> ids, ulong id, ulong offset)
        {
            if (!ids.TryGetValue(id, out var value))
                ids[id] = value = offset + (ulong)ids.Count + 1;
            return value;
        }
        protected override void Dispose(bool disposing) => inner.Dispose();
        public override void StartEntry(DateTime t) => inner.StartEntry(t);
        public override void EndEntry() => inner.EndEntry();
        public override void Flush() => inner.Flush();
        public override ReplayRecorder.Output Emit() { inner.Emit(); return this; }
        public override ReplayRecorder.Output Emit(string v)
        {
            if (v != _allowedString)
                throw new InvalidDataException("Unreviewed text in combat evidence");
            _allowedString = null;
            inner.Emit(v); return this;
        }
        public override ReplayRecorder.Output Emit(ulong v, string format = "d") { inner.Emit(format == "X8" ? ActorID(v) : v, format); return this; }
        public override ReplayRecorder.Output EmitActor(ulong id) { inner.EmitActor(ActorID(id)); return this; }
        public override ReplayRecorder.Output Emit(ActorStatus v)
        {
            inner.Emit(new ActorStatus(v.ID, v.Extra, v.ExpireAt, ActorID(v.SourceID))); return this;
        }
        public override ReplayRecorder.Output Emit(List<ActorCastEvent.Target> targets)
        {
            inner.Emit(targets.Count);
            foreach (var t in targets) { inner.Emit(ActorID(t.ID)); inner.Emit(t.Effects); }
            return this;
        }
        public override ReplayRecorder.Output Emit(in ActionEffects v) { inner.Emit(v); return this; }
        public override ReplayRecorder.Output EmitFloatPair(float a, float b) { inner.EmitFloatPair(a, b); return this; }
        public override ReplayRecorder.Output Emit(FourCC v) { inner.Emit(v); return this; }
        public override ReplayRecorder.Output Emit(double v, string format = "g17") { inner.Emit(v, format); return this; }
        public override ReplayRecorder.Output Emit(Vector3 v) { inner.Emit(v); return this; }
        public override ReplayRecorder.Output Emit(Angle v) { inner.Emit(v); return this; }
        public override ReplayRecorder.Output Emit(bool v) { inner.Emit(v); return this; }
        public override ReplayRecorder.Output Emit(sbyte v) { inner.Emit(v); return this; }
        public override ReplayRecorder.Output Emit(short v) { inner.Emit(v); return this; }
        public override ReplayRecorder.Output Emit(int v) { inner.Emit(v); return this; }
        public override ReplayRecorder.Output Emit(long v) { inner.Emit(v); return this; }
        public override ReplayRecorder.Output Emit(byte[] v) { inner.Emit(v); return this; }
        public override ReplayRecorder.Output Emit(ActionID v) { inner.Emit(v); return this; }
        public override ReplayRecorder.Output Emit(Class v) { inner.Emit(v); return this; }
        public override ReplayRecorder.Output Emit(float v, string format = "g9") { inner.Emit(v, format); return this; }
        public override ReplayRecorder.Output Emit(byte v, string format = "d") { inner.Emit(v, format); return this; }
        public override ReplayRecorder.Output Emit(ushort v, string format = "d") { inner.Emit(v, format); return this; }
        public override ReplayRecorder.Output Emit(uint v, string format = "d") { inner.Emit(v, format); return this; }
    }
}
