using System.Reflection;
using Meitou.Game.Host;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Network;

namespace Meitou.PortNetwork;

// Source-linked so each Workshop package remains self-contained.
internal static class Peer
{
    static readonly FieldInfo? Host = typeof(ModFrame).GetField("_host", BindingFlags.NonPublic | BindingFlags.Instance);
    static readonly FieldInfo? Session = Host?.FieldType.GetField("Session", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
    public static bool Replica(ClientSession? session) => session is { HasWorld: false };
    public static bool Replica(ModFrame frame) =>
        Host?.GetValue(frame) is { } host && Session?.GetValue(host) is ClientSession { HasWorld: false };

    public static bool Owns(World world, SimCommand command, CharacterId id) =>
        world.Players.SeatOf(command) is { } seat && world.Characters.TryResolveNext(id, out int slot)
        && world.Characters.Cold(slot) is { IsPlayer: true } actor && seat.Faction.Includes(actor)
        && !world.Squads.IsIndependent(actor.SquadId)
        && (seat.Id == 0 || seat.Faction.Roles.MayControl(actor.SquadId, seat.MemberKey));

    public static void WriteId(BinaryWriter writer, CharacterId id)
    {
        writer.Write(id.Slot);
        writer.Write(id.Generation);
    }

    public static CharacterId ReadId(BinaryReader reader)
    {
        int slot = reader.ReadInt32(), generation = reader.ReadInt32();
        if (slot < 0 || generation < 0) throw new InvalidDataException("Invalid character handle.");
        return new CharacterId(slot, generation);
    }
}

// Seat and tick are supplied by Meitou. Only the handle and a bounded action cross the wire.
internal sealed class ActorCodec<T>(Func<T, CharacterId> actor, Func<T, byte> action,
    Func<CharacterId, byte, long, T> create, byte max) : ICommandCodec<T> where T : SimCommand
{
    public void Write(BinaryWriter writer, T command)
    {
        Peer.WriteId(writer, actor(command));
        writer.Write(action(command));
    }

    public T Read(BinaryReader reader, long tick)
    {
        var id = Peer.ReadId(reader);
        byte kind = reader.ReadByte();
        if (kind > max) throw new InvalidDataException("Unknown action.");
        return create(id, kind, tick);
    }
}

internal static class Packet
{
    static readonly System.Text.Json.JsonSerializerOptions Options = new()
    {
        MaxDepth = 16,
        IncludeFields = true,
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals
    };

    public static void Write<T>(BinaryWriter writer, T data, int limit)
    {
        var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(data, Options);
        if (bytes.Length > limit) throw new InvalidDataException("Mod packet too large.");
        writer.Write(bytes.Length);
        writer.Write(bytes);
    }

    public static T Read<T>(BinaryReader reader, int limit)
    {
        int length = reader.ReadInt32();
        if (length <= 0 || length > limit) throw new InvalidDataException("Invalid mod packet size.");
        var bytes = reader.ReadBytes(length);
        if (bytes.Length != length) throw new EndOfStreamException();
        try { return System.Text.Json.JsonSerializer.Deserialize<T>(bytes, Options) ?? throw new InvalidDataException(); }
        catch (System.Text.Json.JsonException error) { throw new InvalidDataException("Invalid mod data.", error); }
    }
}

internal sealed class ViewCodec<T> : ISnapshotExtraCodec<T> where T : class
{
    public void Write(BinaryWriter writer, T data) => Packet.Write(writer, data, 512 * 1024);
    public T Read(BinaryReader reader) => Packet.Read<T>(reader, 512 * 1024);
}

internal sealed class RequestCodec<T>(Func<T, long, T> rebuild) : ICommandCodec<T> where T : SimCommand
{
    public void Write(BinaryWriter writer, T command) => Packet.Write(writer, command, 8192);
    public T Read(BinaryReader reader, long tick) => rebuild(Packet.Read<T>(reader, 8192), tick);
}
