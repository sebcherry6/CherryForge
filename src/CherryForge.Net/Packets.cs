using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using CherryForge.Core.Fight;

namespace CherryForge.Net;

// What goes over the wire. Every message starts with a byte saying what it is:
//   1 Inputs    - a run of one player's inputs, newest last, plus the newest frame of the other's they've got
//   2 Checksum  - a fingerprint of the fight after a frame, to spot two games drifting apart
//   3 Lobby     - JSON, for everything before and between fights (picks, ready, start, the bracket)
//   4 Watch     - a run of both players' final inputs, from the fight's P1 to everyone spectating
// Numbers are little-endian. Inputs are 16 bits each (twelve buttons).
public static class Packets
{
    public const byte InputsKind = 1;
    public const byte ChecksumKind = 2;
    public const byte LobbyKind = 3;
    public const byte WatchKind = 4;

    // the most frames one Watch message carries
    public const int MaxWatchFrames = 120;

    // the most inputs one message carries
    public const int MaxInputs = 64;

    public static byte[] Inputs(int firstFrame, ReadOnlySpan<InputButtons> inputs, int ack)
    {
        int count = Math.Min(inputs.Length, MaxInputs);
        var data = new byte[1 + 4 + 1 + count * 2 + 4];
        data[0] = InputsKind;
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(1), firstFrame);
        data[5] = (byte)count;
        for (int i = 0; i < count; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(6 + i * 2), (ushort)inputs[i]);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(6 + count * 2), ack);
        return data;
    }

    public static bool ReadInputs(byte[] data, out int firstFrame, out InputButtons[] inputs, out int ack)
    {
        firstFrame = 0;
        inputs = Array.Empty<InputButtons>();
        ack = -1;
        if (data.Length < 6 || data[0] != InputsKind)
            return false;
        int count = data[5];
        if (data.Length < 6 + count * 2 + 4)
            return false;
        firstFrame = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(1));
        inputs = new InputButtons[count];
        for (int i = 0; i < count; i++)
            inputs[i] = (InputButtons)BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(6 + i * 2));
        ack = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(6 + count * 2));
        return true;
    }

    // match = which fight in the room this is (so an old fight's frames are never shown in the next one)
    public static byte[] Watch(int match, int firstFrame, ReadOnlySpan<(InputButtons P1, InputButtons P2)> frames)
    {
        int count = Math.Min(frames.Length, MaxWatchFrames);
        var data = new byte[1 + 4 + 4 + 1 + count * 4];
        data[0] = WatchKind;
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(1), match);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(5), firstFrame);
        data[9] = (byte)count;
        for (int i = 0; i < count; i++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(10 + i * 4), (ushort)frames[i].P1);
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(12 + i * 4), (ushort)frames[i].P2);
        }
        return data;
    }

    public static bool ReadWatch(byte[] data, out int match, out int firstFrame, out (InputButtons P1, InputButtons P2)[] frames)
    {
        match = 0;
        firstFrame = 0;
        frames = Array.Empty<(InputButtons, InputButtons)>();
        if (data.Length < 10 || data[0] != WatchKind)
            return false;
        int count = data[9];
        if (data.Length < 10 + count * 4)
            return false;
        match = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(1));
        firstFrame = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(5));
        frames = new (InputButtons, InputButtons)[count];
        for (int i = 0; i < count; i++)
            frames[i] = ((InputButtons)BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(10 + i * 4)),
                         (InputButtons)BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(12 + i * 4)));
        return true;
    }

    public static byte[] Checksum(int frame, uint checksum)
    {
        var data = new byte[9];
        data[0] = ChecksumKind;
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(1), frame);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(5), checksum);
        return data;
    }

    public static bool ReadChecksum(byte[] data, out int frame, out uint checksum)
    {
        frame = 0;
        checksum = 0;
        if (data.Length < 9 || data[0] != ChecksumKind)
            return false;
        frame = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(1));
        checksum = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(5));
        return true;
    }

    // empty fields left out: Epic packets top out at 1170 bytes, and a tournament's room message is the
    // biggest thing sent
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault
    };

    public static byte[] Lobby(LobbyMessage message)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(message, Json);
        var data = new byte[json.Length + 1];
        data[0] = LobbyKind;
        json.CopyTo(data, 1);
        return data;
    }

    public static LobbyMessage? ReadLobby(byte[] data)
    {
        if (data.Length < 2 || data[0] != LobbyKind)
            return null;
        try
        {
            return JsonSerializer.Deserialize<LobbyMessage>(data.AsSpan(1), Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string Describe(byte[] data) => data.Length == 0 ? "empty" : data[0] switch
    {
        InputsKind => "inputs",
        ChecksumKind => "checksum",
        LobbyKind => "lobby " + Encoding.UTF8.GetString(data, 1, data.Length - 1),
        WatchKind => "watch",
        _ => $"unknown {data[0]}"
    };
}

// Everything said in a room. Kind says which fields mean anything:
//   hello  - Name, Version: sent to everyone on arriving; everyone answers with a pick (and the host with
//            the room)
//   pick   - Name, Fighter, Simple, Ready, InFight, Rating: your fighter, whether you're locked in (duels),
//            whether you're off fighting or watching, and your rating (for ranked duels)
//   room   - from the host: Tournament, Arena (duels), and for a tournament Format, Phase, Players (the
//            seeding) and Steps (every result and forfeit so far - each screen rebuilds the bracket from them)
//   start  - from the host to everyone: Fight (a number for this fight), Tournament and Match (the bracket
//            match), P1Id/P2Id who fights, P1/P2 their fighters, P1Name/P2Name, P1Simple/P2Simple, Arena.
//            The two fighters play it; everyone else watches P1's feed.
//   result - to the host: Match, Winner (a player id)
//   leave  - going back to the menu
public sealed record LobbyMessage(string Kind)
{
    public string? Name { get; init; }
    public int Version { get; init; }
    public string? Fighter { get; init; }
    public bool Simple { get; init; }
    public bool Ready { get; init; }
    public bool InFight { get; init; }
    public int Rating { get; init; }
    public int Arena { get; init; }
    public bool Tournament { get; init; }
    public int Format { get; init; }
    public int Phase { get; init; }
    public List<string>? Players { get; init; }
    public string? Steps { get; init; }
    public int Fight { get; init; }
    public int Match { get; init; }
    public string? P1 { get; init; }
    public string? P2 { get; init; }
    public string? P1Id { get; init; }
    public string? P2Id { get; init; }
    public string? P1Name { get; init; }
    public string? P2Name { get; init; }
    public bool P1Simple { get; init; }
    public bool P2Simple { get; init; }
    public string? Winner { get; init; }
}
