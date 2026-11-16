namespace CherryForge.Core.Sff;

// SFF v2 stores 4 bytes per colour (R, G, B, unused), we only keep the RGB part.
public readonly record struct SffColour(byte R, byte G, byte B);
