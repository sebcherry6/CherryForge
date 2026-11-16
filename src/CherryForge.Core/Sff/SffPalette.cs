namespace CherryForge.Core.Sff;

// Characters usually have a handful of these (1,1), (1,2)... one per colour choice on the select screen.
public sealed record SffPalette(int Group, int Number, IReadOnlyList<SffColour> Colours);
