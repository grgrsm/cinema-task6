using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using MovieShowcase.Models;
namespace MovieShowcase.Services;
public record VideoJob(string Status, string? Error = null);
// Renders one video per movie on demand; the file is a cache so a seed keeps its video
public class VideoService(IHttpClientFactory clients, IWebHostEnvironment env, ILogger<VideoService> log) {
    readonly ConcurrentDictionary<string, VideoJob> _jobs = new();
    string File_(string id) => Path.Combine(env.WebRootPath, "generated", id + ".mp4");
    public string? Url(string id) => File.Exists(File_(id)) ? $"/generated/{id}.mp4" : null;
    public VideoJob Get(string id) => Url(id) != null ? new("completed") : _jobs.GetValueOrDefault(id) ?? new("none");
    public VideoJob Start(string id, Movie movie) {
        lock (_jobs) {
            if (Get(id).Status is "completed" or "generating") return Get(id);
            _jobs[id] = new("generating");
        }
        _ = Task.Run(async () => {
            try { await RenderAsync(id, movie); _jobs.TryRemove(id, out _); }
            catch (Exception e) { log.LogError(e, "Trailer {Id} failed", id); _jobs[id] = new("failed", e.Message); }
        });
        return Get(id);
    }
    static string Env(string name) => Environment.GetEnvironmentVariable(name)?.Trim().Trim('"', '\'') is { Length: > 0 } v ? v : throw new InvalidOperationException($"{name} is not set.");
    async Task<JsonNode> SendAsync(HttpMethod method, string url, string header, string value, object? body = null) {
        using var req = new HttpRequestMessage(method, url);
        req.Headers.TryAddWithoutValidation(header, value);
        if (body != null) req.Content = JsonContent.Create(body);
        using var res = await clients.CreateClient().SendAsync(req);
        if (res.StatusCode == HttpStatusCode.PaymentRequired) throw new InvalidOperationException("Not enough Magic Hour credits.");
        if (!res.IsSuccessStatusCode) {
            var detail = await res.Content.ReadAsStringAsync();
            log.LogError("{Host} returned {Status}: {Detail}", req.RequestUri!.Host, (int)res.StatusCode, detail[..Math.Min(detail.Length, 500)]);
            throw new InvalidOperationException($"{req.RequestUri.GetLeftPart(UriPartial.Path)} request failed ({(int)res.StatusCode}).");
        }
        return JsonNode.Parse(await res.Content.ReadAsStringAsync())!;
    }
    async Task RenderAsync(string id, Movie m) {
        var gemini = await SendAsync(HttpMethod.Post, $"{Env("GEMINI_API_URL").TrimEnd('/')}/models/{Env("GEMINI_MODEL")}:generateContent", "x-goog-api-key", Env("GEMINI_API_KEY"), new {
            contents = new[] { new { parts = new[] { new { text = $"Write one video prompt under 900 characters for a 5 second cinematic trailer shot: atmosphere, lighting, camera movement, characters. No on-screen text. Return only the prompt.\nTitle: {m.Title}\nGenre: {m.Genre}\nYear: {m.ReleaseYear}\nStory: {m.Synopsis}" } } } },
            generationConfig = new { temperature = 0, seed = Seeded.Stream(id, "prompt").Next() } });
        var prompt = gemini["candidates"]![0]!["content"]!["parts"]![0]!["text"]!.GetValue<string>();
        var api = Env("MAGIC_HOUR_API_URL").TrimEnd('/') + "/"; var auth = "Bearer " + Env("MAGIC_HOUR_API_KEY");
        var job = await SendAsync(HttpMethod.Post, api + "text-to-video", "Authorization", auth,
            new { end_seconds = 5, aspect_ratio = "16:9", resolution = Env("MAGIC_HOUR_RESOLUTION"), style = new { prompt } });
        for (var i = 0; i < 180; i++) {
            await Task.Delay(TimeSpan.FromSeconds(5));
            var res = await SendAsync(HttpMethod.Get, api + "video-projects/" + job["id"]!.GetValue<string>(), "Authorization", auth);
            var status = res["status"]!.GetValue<string>();
            if (status is "error" or "canceled") throw new InvalidOperationException("Magic Hour could not render this video.");
            if (status != "complete") continue;
            var bytes = await clients.CreateClient().GetByteArrayAsync(res["downloads"]![0]!["url"]!.GetValue<string>());
            Directory.CreateDirectory(Path.GetDirectoryName(File_(id))!);
            await File.WriteAllBytesAsync(File_(id) + ".part", bytes);
            File.Move(File_(id) + ".part", File_(id), true);
            return;
        }
        throw new InvalidOperationException("Generation timed out.");
    }
}
