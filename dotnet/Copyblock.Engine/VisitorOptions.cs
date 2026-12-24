using Copyblock.AspNetCore;
using Copyblock.Captcha;

// Preserve the original public names for existing site configurations.
namespace Copyblock.AspNetCore
{
    public enum CopyblockMode { Observe, Enforce }
    public enum DetectionResponse { Forbidden, Decoy }
    public enum DecoyTemplate { Notice, Studio, Journal, Catalogue, Coast, Unstable }
}

namespace Copyblock.Engine
{
    // Route selection belongs to each adapter. The engine snapshots these settings at startup.
    public class VisitorOptions
    {
        public CopyblockMode Mode { get; set; } = CopyblockMode.Observe;
        public DetectionResponse OnDetection { get; set; } = ResponseChoice.Read("COPYBLOCK_RESPONSE", DetectionResponse.Forbidden);
        public PuzzleKind Puzzle { get; set; } = ResponseChoice.Read("COPYBLOCK_PUZZLE", PuzzleKind.Symbols);
        public DecoyTemplate Decoy { get; set; } = ResponseChoice.Read("COPYBLOCK_DECOY", DecoyTemplate.Notice);
        public string? BrandPath { get; set; } = Environment.GetEnvironmentVariable("COPYBLOCK_BRAND_PATH");
        public string? BrandFile { get; set; } = Environment.GetEnvironmentVariable("COPYBLOCK_BRAND_FILE");
    }
}
