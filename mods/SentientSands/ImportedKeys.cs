using Meitou.Data.Save;
using Meitou.Simulation;

namespace Meitou.SentientSands;

/// <summary>
/// The server keys of an imported game's characters. An import starts with no lasting ids (docs/modding.md "Character ids"), so each character
/// would get a new key, and the server a new, provisional profile beside the old one (player report: a second record of the player's character
/// with a random bio). The characters an import brings are the save's platoon files unchanged, so each still knows the save handle it was made
/// from; that save's <c>meitou-mods/character-ids.json</c> gives the handle's lasting id. The old key goes on the character as this mod's tag
/// (<see cref="ServerMessage.KeyOf"/>), which the new game's saves keep.
/// </summary>
static class ImportedKeys
{
    /// <summary>Gives the characters of an import from the save at <paramref name="folder"/> their keys in that save; the count carried.</summary>
    public static int Carry(World world, string folder)
    {
        var old = OldKeys(Path.Combine(folder, SaveFolder.LastingIdsName));
        var table = world.Characters;
        int carried = 0;
        for (int i = 0; i < table.Next.Length && old.Count > 0; i++)
        {
            if (table.Cold(i) is not { Save.Source: { } source } || !old.TryGetValue(source.Handle, out var was)) continue;
            if (was.Record != source.RecordId) continue;

            if (world.CharacterTags.Set(table.IdOf(i), ServerMessage.Mod, was.Key)) carried++;
        }
        return carried;
    }

    /// <summary>
    /// The keys of a save's characters by save handle, with the record each was made from: this mod's tag on one (an earlier import's key), else
    /// its lasting id's key. None when the save has no ids (made without the port) or they do not read.
    /// </summary>
    static Dictionary<Hand, (string Record, string Key)> OldKeys(string path)
    {
        var keys = new Dictionary<Hand, (string Record, string Key)>();
        if (!File.Exists(path) || SaveLastingIds.Read(File.ReadAllBytes(path)) is not { } contents) return keys;

        foreach (var e in contents.Entries)
        {
            string? tag = e.Tags is { } tags && tags.TryGetValue(ServerMessage.Mod, out string? t) ? t : null;
            keys.TryAdd(e.Hand, (e.Record, tag ?? ServerMessage.LastingKey(new LastingId(e.Id))));
        }
        return keys;
    }
}
