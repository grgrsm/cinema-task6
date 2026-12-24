using MovieShowcase.Models;
namespace MovieShowcase.Services;
public class TrailerService(IWebHostEnvironment env, IMovieService movies) {
    public object Create(string id, Movie m) {
        var r = Seeded.Stream(id, "trailer");
        var files = Directory.GetFiles(Path.Combine(env.WebRootPath, "clips"), "*.mp4").Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray();
        var clips = Enumerable.Range(0, r.Next(2, 4)).Select(_ => new {
            src = files.Length > 0 ? "/clips/" + Uri.EscapeDataString(r.Pick(files)!) : null,
            start = r.NextDouble(), speed = 0.7 + r.NextDouble() * 0.7, zoom = 1 + r.NextDouble() * 0.35, hue = r.Next(360),
            filter = $"hue-rotate({r.Next(-40, 41)}deg) saturate({r.Next(60, 161)}%) contrast({r.Next(90, 131)}%)"
        }).ToArray();
        var scale = new[] { 0, 3, 5, 7, 10, 12, 15 };
        var root = 110 * Math.Pow(2, r.Next(8) / 12.0);
        return new {
            clips,
            captions = new[] { movies.Locales[id.Split('-')[0]].Tagline, m.Cast[0], m.Title },
            anims = Enumerable.Range(0, 3).Select(_ => r.Next(4)).ToArray(),
            transition = r.Next(3), font = r.Pick(new[] { "Georgia", "Impact", "Trebuchet MS", "Courier New" }),
            beat = 0.3 + r.NextDouble() * 0.25, wave = r.Pick(new[] { "sine", "triangle", "sawtooth" }),
            notes = Enumerable.Range(0, 16).Select(_ => root * Math.Pow(2, r.Pick(scale) / 12.0)).ToArray()
        };
    }
}
