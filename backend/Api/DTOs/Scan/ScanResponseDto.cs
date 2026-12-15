public record ScanResponseDto
(
    Guid Id, List<ShotResultDto> Shots, string Status, int ExpectedCount, int DetectedCount
);