using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.JellyFeed.Services;

/// <summary>
/// Payload received from File Transformation when patching a served web file.
/// </summary>
public sealed class FileTransformationPatchPayload
{
    /// <summary>
    /// Gets or sets the current contents of the requested web file.
    /// </summary>
    [JsonPropertyName("contents")]
    public string? Contents { get; set; }
}
