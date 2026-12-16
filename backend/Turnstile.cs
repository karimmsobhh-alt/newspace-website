using System.Text.Json.Serialization;

namespace NewSpace.Api;

/// <summary>Cloudflare Turnstile, bound from the "Turnstile" section (Turnstile__SecretKey). Disabled while no secret is set.</summary>
public sealed class TurnstileOptions
{
    public string? SecretKey { get; set; }
    public bool Enabled => !string.IsNullOrWhiteSpace(SecretKey);
}

public enum TurnstileResult { Passed, Rejected, Unavailable }

public sealed class TurnstileVerifier(HttpClient http, TurnstileOptions options, ILogger<TurnstileVerifier> logger)
{
    private static readonly Uri Endpoint = new("https://challenges.cloudflare.com/turnstile/v0/siteverify");

    public async Task<TurnstileResult> VerifyAsync(string? token, string? remoteIp, CancellationToken ct)
    {
        if (!options.Enabled) return TurnstileResult.Passed;
        // Tokens are at most 2048 characters.
        if (string.IsNullOrWhiteSpace(token) || token.Length > 2048) return TurnstileResult.Rejected;
        var fields = new Dictionary<string, string> { ["secret"] = options.SecretKey!, ["response"] = token };
        if (!string.IsNullOrEmpty(remoteIp)) fields["remoteip"] = remoteIp;
        try
        {
            using var response = await http.PostAsync(Endpoint, new FormUrlEncodedContent(fields), ct);
            if (!response.IsSuccessStatusCode) { logger.LogWarning("Turnstile verification returned HTTP {Status}.", (int)response.StatusCode); return TurnstileResult.Unavailable; }
            var result = await response.Content.ReadFromJsonAsync<SiteVerifyResponse>(ct);
            if (result?.Success == true) return TurnstileResult.Passed;
            var codes = result?.ErrorCodes ?? [];
            // Configuration faults are ours, not the visitor's.
            if (codes.Any(c => c is "missing-input-secret" or "invalid-input-secret" or "internal-error"))
            { logger.LogError("Turnstile verification failed with {Codes}; check Turnstile__SecretKey.", string.Join(",", codes)); return TurnstileResult.Unavailable; }
            return TurnstileResult.Rejected;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            if (ct.IsCancellationRequested) throw;
            logger.LogWarning("Turnstile verification could not be reached ({ErrorType}).", e.GetType().Name);
            return TurnstileResult.Unavailable;
        }
    }

    private sealed record SiteVerifyResponse(
        [property: JsonPropertyName("success")] bool Success,
        [property: JsonPropertyName("error-codes")] string[]? ErrorCodes);
}
