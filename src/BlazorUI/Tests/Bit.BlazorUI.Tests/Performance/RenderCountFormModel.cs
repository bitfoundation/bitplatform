using System.ComponentModel.DataAnnotations;

namespace Bit.BlazorUI.Tests.Performance;

/// <summary>The model of <see cref="RenderCountFormHost"/>: every field validated, so the validator has something to say about each.</summary>
public class RenderCountFormModel
{
    [Required] public string? Text1 { get; set; } = "a";
    [Required] public string? Text2 { get; set; } = "a";
    [Required] public string? Text3 { get; set; } = "a";
    [Required] public string? Text4 { get; set; } = "a";
    [Required] public string? Text5 { get; set; } = "a";
    [Required] public string? Text6 { get; set; } = "a";
    [Required] public string? Text7 { get; set; } = "a";
    [Required] public string? Text8 { get; set; } = "a";

    [Range(0, 100)] public int Number1 { get; set; } = 1;
    [Range(0, 100)] public int Number2 { get; set; } = 1;
    [Range(0, 100)] public int Number3 { get; set; } = 1;
    [Range(0, 100)] public int Number4 { get; set; } = 1;
    [Range(0, 100)] public int Number5 { get; set; } = 1;
    [Range(0, 100)] public int Number6 { get; set; } = 1;

    [Range(typeof(bool), "false", "true")] public bool Check1 { get; set; }
    [Range(typeof(bool), "false", "true")] public bool Check2 { get; set; }
    [Range(typeof(bool), "false", "true")] public bool Check3 { get; set; }
    [Range(typeof(bool), "false", "true")] public bool Check4 { get; set; }
    [Range(typeof(bool), "false", "true")] public bool Check5 { get; set; }
    [Range(typeof(bool), "false", "true")] public bool Check6 { get; set; }
}
