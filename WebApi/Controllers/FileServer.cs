using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using System.Text.RegularExpressions;
using ViviliamApi2.Controllers;

/// <summary>
/// Serves app assets (images, audio, voiceover, video).
/// When <c>Assets:CdnBaseUrl</c> is configured (e.g. the Cloudflare R2 custom domain),
/// requests are redirected to <c>{CdnBaseUrl}/assets/{folder}/{file}</c>; otherwise files
/// are served from <c>wwwroot/assets</c> on local disk.
/// </summary>
[ApiController]
[Route("")]
public class FileController : BaseViviliamController
{
    // Single path segment only: no slashes, backslashes, or other separators.
    private static readonly Regex SafeFileName = new(@"^[a-zA-Z0-9_. -]+$", RegexOptions.Compiled);
    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    private readonly string _assetsRoot;
    private readonly string? _cdnBaseUrl;

    public FileController(IWebHostEnvironment env, IConfiguration configuration)
    {
        _assetsRoot = Path.GetFullPath(Path.Combine(env.WebRootPath, "assets"));
        var cdn = configuration["Assets:CdnBaseUrl"];
        _cdnBaseUrl = string.IsNullOrWhiteSpace(cdn) ? null : cdn.Trim().TrimEnd('/');
    }

    [HttpGet("assets/voiceover/{jsonName}")]
    public IActionResult GetImage_json(string jsonName)
        => ServeAsset("voiceover", jsonName, "application/json");

    [HttpGet("assets/homeimages/{imageName}")]
    public IActionResult GetImage(string imageName)
    {
        LogIncomingRequest("File/GetImage", imageName);
        try
        {
            return ServeAsset("homeimages", imageName, contentType: null, invalidMessage: "Invalid image name.");
        }
        catch (Exception ex)
        {
            LogException("File/GetImage", ex);
            return StatusCode(500, _exceptionMessage);
        }
    }

    [HttpGet("assets/audio/{audioName}")]
    public IActionResult GetAudio(string audioName)
        => ServeAsset("audio", audioName, "audio/mpeg", enableRangeProcessing: true);

    [HttpGet("assets/voiceover/1_WEB/{audioName}")]
    public IActionResult GetAudio_WEB(string audioName)
        => ServeAsset("voiceover/1_WEB", audioName, "audio/mpeg", enableRangeProcessing: true);

    [HttpGet("assets/voiceover/2_KJV/{audioName}")]
    public IActionResult GetAudio_2_KJV(string audioName)
        => ServeAsset("voiceover/2_KJV", audioName, "audio/mpeg", enableRangeProcessing: true);

    [HttpGet("assets/voiceover/3_BSI/{audioName}")]
    public IActionResult GetAudio_3_BSI(string audioName)
        => ServeAsset("voiceover/3_BSI", audioName, "audio/mpeg", enableRangeProcessing: true);

    [HttpGet("assets/voiceover/5_ETB/{audioName}")]
    public IActionResult GetAudio_5_ETB(string audioName)
        => ServeAsset("voiceover/5_ETB", audioName, "audio/mpeg", enableRangeProcessing: true);

    [HttpGet("assets/audio/Proverbs/{audioName}")]
    public IActionResult GetAudio_Proverbs(string audioName)
        => ServeAsset("audio/Proverbs", audioName, "audio/mpeg", enableRangeProcessing: true);

    [HttpGet("assets/audio/Psalms/{audioName}")]
    public IActionResult GetAudio_Psalms(string audioName)
        => ServeAsset("audio/Psalms", audioName, "audio/mpeg", enableRangeProcessing: true);

    [HttpGet("assets/video/{videoName}")]
    public IActionResult GetVideo(string videoName)
        => ServeAsset("video", videoName, "video/mp4", enableRangeProcessing: true);

    /// <param name="folder">Fixed folder under assets/ (never user input).</param>
    /// <param name="fileName">User-supplied file name; validated before use.</param>
    /// <param name="contentType">MIME type, or null to infer from the extension.</param>
    private IActionResult ServeAsset(
        string folder,
        string fileName,
        string? contentType,
        bool enableRangeProcessing = false,
        string invalidMessage = "Invalid file name.")
    {
        if (!IsSafeFileName(fileName))
        {
            return BadRequest(invalidMessage);
        }

        if (_cdnBaseUrl is not null)
        {
            // Bucket keys mirror the API path: assets/{folder}/{file}.
            return Redirect($"{_cdnBaseUrl}/assets/{folder}/{Uri.EscapeDataString(fileName)}");
        }

        var folderRoot = Path.GetFullPath(Path.Combine(_assetsRoot, folder));
        var fullPath = Path.GetFullPath(Path.Combine(folderRoot, fileName));

        // Defence in depth: the resolved path must stay inside the intended folder.
        if (!string.Equals(Path.GetDirectoryName(fullPath), folderRoot, StringComparison.Ordinal))
        {
            return BadRequest(invalidMessage);
        }

        if (!System.IO.File.Exists(fullPath))
        {
            return NotFound("File not found.");
        }

        contentType ??= ContentTypes.TryGetContentType(fullPath, out var mimeType)
            ? mimeType
            : "application/octet-stream";

        return PhysicalFile(fullPath, contentType, enableRangeProcessing);
    }

    private bool IsSafeFileName(string fileName)
        => IsValidFileName(fileName)
           && SafeFileName.IsMatch(fileName)
           && fileName.Trim('.', ' ').Length > 0;
}
