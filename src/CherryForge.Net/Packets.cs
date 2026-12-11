using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using CherryForge.Core.Fight;

namespace CherryForge.Net;

// What goes over the wire. Every message starts with a byte saying what it is:
//   1 Inputs    - a run of one player's inputs, newest last, plus the newest frame of the other's they've got
//   2 Checksum  - a fingerprint of the fight after a frame, to spot two games drifting apart
//   3 Lobby     - JSON, for everything before and between fights (picks, ready, start)
// Numbers are little-endian. Inputs are 16 bits each (twelve buttons).
public static class Packets
{
    public const byte InputsKind = 1;
    public const byte ChecksumKind = 2;
    public const byte LobbyKind = 3;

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

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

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
        _ => $"unknown {data[0]}"
    };
}

// Everything said in the lobby. Kind says which fields mean anything:
//   hello  - Name, Version: sent by both as soon as they're connected
//   pick   - Fighter, Simple, Ready: what you've got highlighted, and whether you're locked in
//   arena  - Arena: the host's choice
//   start  - P1, P2, Arena, P1Simple, P2Simple: the host starting the fight - both build the same match
//   leave  - going back to the menu
public sealed record LobbyMessage(string Kind)
{
    public string? Name { get; init; }
    public int Version { get; init; }
    public string? Fighter { get; init; }
    public bool Simple { get; init; }
    public bool Ready { get; init; }
    public int Arena { get; init; }
    public string? P1 { get; init; }
    public string? P2 { get; init; }
    public bool P1Simple { get; init; }
    public bool P2Simple { get; init; }
}
