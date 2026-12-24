using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace MovieShowcase.Services;
public class Generator(HttpClient http, string root) {
    static readonly string[] Keys = ["genres", "adjectives", "nouns", "openings", "endings", "reviews", "outlets"];
    static string Env(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v : throw new InvalidOperationException($"Set {name} in .env first.");

    async Task<JsonNode> SendAsync(HttpRequestMessage req) {
        using var res = await http.SendAsync(req);
        if (res.StatusCode == HttpStatusCode.PaymentRequired) throw new InvalidOperationException("Not enough Magic Hour credits.");
        res.EnsureSuccessStatusCode();
        return JsonNode.Parse(await res.Content.ReadAsStringAsync())!;
    }
    async Task<JsonNode> GeminiAsync(string prompt) {
        var req = new HttpRequestMessage(HttpMethod.Post, $"{Env("GEMINI_API_URL")}models/{Env("GEMINI_MODEL")}:generateContent") {
            Content = JsonContent.Create(new { contents = new[] { new { parts = new[] { new { text = prompt } } } }, generationConfig = new { responseMimeType = "application/json" } })
        };
        req.Headers.Add("x-goog-api-key", Env("GEMINI_API_KEY"));
        var res = await SendAsync(req);
        return JsonNode.Parse(res["candidates"]![0]!["content"]!["parts"]![0]!["text"]!.GetValue<string>())!;
    }
    Task<JsonNode> MagicHourAsync(HttpMethod method, string path, object? body = null) {
        var req = new HttpRequestMessage(method, Env("MAGIC_HOUR_API_URL") + path);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Env("MAGIC_HOUR_API_KEY"));
        if (body != null) req.Content = JsonContent.Create(body);
        return SendAsync(req);
    }
    public async Task DataAsync() {
        var path = Path.Combine(root, "locales.json");
        var locales = JsonNode.Parse(await File.ReadAllTextAsync(path))!.AsObject();
        foreach (var (code, locale) in locales) {
            var data = await GeminiAsync($"Fictional movie showcase data in the language of locale {code}. Return a JSON object with string arrays: {string.Join(", ", Keys)}. " +
                $"12 genres, 60 of each other key. openings and endings are sentences that combine into any synopsis. The title pattern is '{locale!["title"]}' (0 = adjective, 1 = noun); every adjective must agree grammatically with every noun.");
            foreach (var key in Keys) {
                if (data[key] is not JsonArray { Count: > 0 } list || list.Any(x => x is null || x.GetValueKind() != JsonValueKind.String || x.GetValue<string>().Trim() == ""))
                    throw new InvalidOperationException($"Invalid Gemini data for {code}; nothing was changed.");
                locale[key] = list.DeepClone();
            }
        }
        await File.WriteAllTextAsync(path, locales.ToJsonString(new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    }
    public async Task ClipsAsync(int count) {
        var folder = Path.Combine(root, "wwwroot", "clips");
        var missing = Enumerable.Range(0, count).Select(i => Path.Combine(folder, $"clip{i:000}.mp4")).Where(f => !File.Exists(f)).ToList();
        if (missing.Count == 0) return;
        var prompts = (await GeminiAsync($"Return a JSON array of {missing.Count} very different prompt strings for 5 second cinematic movie trailer shots, varied genres, places, lighting and camera movement. No on-screen text.")).AsArray();
        foreach (var (file, prompt) in missing.Zip(prompts)) {
            var pending = file + ".job"; // lets a rerun resume without paying twice
            if (!File.Exists(pending)) {
                var job = await MagicHourAsync(HttpMethod.Post, "text-to-video", new { end_seconds = 5, aspect_ratio = "16:9", resolution = Env("MAGIC_HOUR_RESOLUTION"), style = new { prompt = prompt!.GetValue<string>() } });
                await File.WriteAllTextAsync(pending, job["id"]!.GetValue<string>());
            }
            var id = await File.ReadAllTextAsync(pending);
            JsonNode res; string status; var tries = 0;
            do {
                await Task.Delay(TimeSpan.FromSeconds(10));
                res = await MagicHourAsync(HttpMethod.Get, "video-projects/" + id);
                status = res["status"]!.GetValue<string>();
            } while (status is not ("complete" or "error" or "canceled") && ++tries < 180);
            if (status != "complete") {
                if (status is "error" or "canceled") File.Delete(pending);
                throw new InvalidOperationException($"{Path.GetFileName(file)}: status {status}. Run again.");
            }
            await File.WriteAllBytesAsync(file + ".part", await http.GetByteArrayAsync(res["downloads"]![0]!["url"]!.GetValue<string>()));
            File.Move(file + ".part", file);
            File.Delete(pending);
            Console.WriteLine("Saved " + Path.GetFileName(file));
        }
    }
}
