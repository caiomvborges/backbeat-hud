using Windows.Media.Control;
using PlaybackStatus = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using SessionManager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;

namespace BackBeatHud;

/// <summary>O que está em reprodução no PC, em qualquer app que informe a mídia ao Windows.</summary>
public sealed class NowPlaying
{
    private const int MaxLength = 45;

    private SessionManager? _manager;

    /// <summary>Retorna "Artista - Título", ou null se nada estiver em reprodução.</summary>
    public async Task<string?> ReadAsync()
    {
        try
        {
            _manager ??= await SessionManager.RequestAsync();
            if (FindPlaying(_manager) is not { } session) return null;

            var media = await session.TryGetMediaPropertiesAsync();
            return Format(media?.Artist, media?.Title);
        }
        catch (Exception)
        {
            // O app de mídia pode fechar no meio da leitura, com erros COM variados. Tenta de novo no próximo segundo.
            _manager = null;
            return null;
        }
    }

    // O Windows aponta uma sessão como atual, mas ela pode estar pausada enquanto outro app toca.
    private static Session? FindPlaying(SessionManager manager)
    {
        if (manager.GetCurrentSession() is { } current && IsPlaying(current)) return current;

        foreach (var session in manager.GetSessions())
        {
            if (IsPlaying(session)) return session;
        }

        return null;
    }

    private static bool IsPlaying(Session session) =>
        session.GetPlaybackInfo()?.PlaybackStatus == PlaybackStatus.Playing;

    internal static string? Format(string? artist, string? title)
    {
        // Vídeos no navegador e alguns players não informam o artista.
        var text = string.Join(" - ", new[] { artist?.Trim(), title?.Trim() }.Where(part => !string.IsNullOrEmpty(part)));
        if (text.Length == 0) return null;
        if (text.Length <= MaxLength) return text;

        var end = MaxLength - 1;
        if (char.IsHighSurrogate(text[end - 1])) end--;   // Não cortar um emoji ao meio.
        return text[..end].TrimEnd() + "…";
    }
}
