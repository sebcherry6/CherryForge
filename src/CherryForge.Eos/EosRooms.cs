#nullable enable
using CherryForge.Net;

namespace CherryForge.Eos;

// The way in: Epic Online Services if this build has the SDK and eos.json is filled in, otherwise null
// and a reason (the game then falls back to the room server).
public static class EosRooms
{
#if EOS_SDK
    public const bool Built = true;
#else
    public const bool Built = false;
#endif

    public static IRoomService? TryCreate(string folder, string productVersion, out string problem)
    {
#if EOS_SDK
        var config = EosConfig.Load(folder, out problem);
        if (config == null)
            return null;
        return EosRoomService.Start(config, productVersion, out problem);
#else
        problem = "This build doesn't have the Epic Online Services SDK";
        return null;
#endif
    }
}
