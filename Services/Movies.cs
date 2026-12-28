using System.Text;
using System.Text.Json;
using Bogus;
using MovieShowcase.Models;
namespace MovieShowcase.Services;
public record LocaleData(string Name, string[] Genres, string[] Adjectives, string[] Nouns, string[] Titles, string[] Openings, string[] Endings, string[] Reviews, string[] Outlets, string Tagline);
public static class Seeded {
    // FNV-1a: stable across runs, unlike string.GetHashCode
    public static Random Stream(params object[] key) {
        var hash = 14695981039346656037UL;
        foreach (var b in Encoding.UTF8.GetBytes(string.Join('|', key))) hash = (hash ^ b) * 1099511628211UL;
        return new Random(unchecked((int)(hash ^ (hash >> 32))));
    }
    public static T Pick<T>(this Random r, T[] items) => items[r.Next(items.Length)];
    public static int Times(this Random r, double n) => (int)Math.Floor(n) + (r.NextDouble() < n % 1 ? 1 : 0);
    public static List<T> Repeat<T>(this Random r, double n, Func<T> make) => Enumerable.Range(0, r.Times(n)).Select(_ => make()).ToList();
}
public interface IMovieService {
    IReadOnlyDictionary<string, LocaleData> Locales { get; }
    Movie Create(string lang, ulong seed, int number, double likes, double reviews);
    Movie? Find(string id);
}
public class MovieService(IWebHostEnvironment env) : IMovieService {
    public IReadOnlyDictionary<string, LocaleData> Locales { get; } = JsonSerializer.Deserialize<Dictionary<string, LocaleData>>(
        File.ReadAllText(Path.Combine(env.ContentRootPath, "locales.json")), JsonSerializerOptions.Web)!;
    public Movie? Find(string id) => id.Split('-') is [var lang, var s, var n] && Locales.ContainsKey(lang) && ulong.TryParse(s, out var seed) && int.TryParse(n, out var number) && number > 0
        ? Create(lang, seed, number, 0, 0) : null;
    public Movie Create(string lang, ulong seed, int number, double likes, double reviews) {
        var l = Locales[lang];
        Faker Fake(string purpose) => new(lang) { Random = new Randomizer(Seeded.Stream(seed, number, lang, purpose).Next()) };
        var f = Fake("movie");
        var adjectives = f.PickRandom(l.Adjectives, 2).ToArray();
        var nouns = f.PickRandom(l.Nouns, 2).ToArray();
        var title = string.Format(f.PickRandom(l.Titles), adjectives[0], nouns[0], nouns[1], adjectives[1], f.Name.FirstName());
        var genre = f.PickRandom(l.Genres);
        var cast = Enumerable.Range(0, f.Random.Int(1, 4)).Select(_ => f.Name.FullName(f.Person.Gender)).ToArray();
        var director = f.Name.FullName();
        var rv = Fake("reviews");
        var list = Seeded.Stream(seed, number, "count").Repeat(reviews, () => new Review(rv.PickRandom(l.Reviews), rv.Name.FullName(), rv.PickRandom(l.Outlets)));
        var id = $"{lang}-{seed}-{number}";
        return new(id, number, title, genre, cast, director, f.Random.Int(1980, 2026), f.Random.Int(80, 180), f.PickRandom("0+", "6+", "13+", "16+", "18+"),
            $"{f.PickRandom(l.Openings)} {f.PickRandom(l.Endings)}", Seeded.Stream(seed, number, "likes").Times(likes), list);
    }
}
