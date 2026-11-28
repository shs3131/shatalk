using System.Threading;
using System.Threading.Tasks;

namespace ShaTalk.Services;

public interface IVoiceTtsService
{
    bool IsReady { get; }
    string StatusNote { get; }
    Task SpeakAsync(string text, string languageCode, CancellationToken ct = default);
    void Stop();
}

/// <summary>
/// Ready-to-wire local TTS interface for the user's lightweight ~9 MB TR and EN voice models.
/// </summary>
public sealed class VoiceTtsStubService : IVoiceTtsService
{
    public bool IsReady => false;
    public string StatusNote => "Local ~9 MB TR/EN TTS engine slot ready for Phase 2 integration.";

    public Task SpeakAsync(string text, string languageCode, CancellationToken ct = default)
        => Task.CompletedTask;

    public void Stop() { }
}
