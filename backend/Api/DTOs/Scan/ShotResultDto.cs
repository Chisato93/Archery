using System.Text.Json.Serialization;

public record ShotResultDto(
    [property: JsonRequired] int ArrowOrder,
    [property: JsonRequired] string Direction,
    [property: JsonRequired] double NormalizedX,
    [property: JsonRequired] double NormalizedY,
    [property: JsonRequired] int Score
);
