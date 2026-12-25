using Microsoft.AspNetCore.Mvc;
using MovieShowcase.Services;
namespace MovieShowcase.Controllers;
public class HomeController : Controller { [HttpGet("/")] public IActionResult Index() => View(); }
public class MoviesController(IMovieService movies, TrailerService trailers, VideoService videos, IConfiguration config) : Controller {
    int Limit => config.GetValue<int>("PageLimit"); // 0 means unlimited
    [HttpGet("/api/config")] public IActionResult Settings() => Json(new { pageLimit = Limit });
    [HttpGet("/api/locales")] public IActionResult Locales() => Json(movies.Locales.Select(l => new { code = l.Key, name = l.Value.Name }));
    [HttpGet("/api/movies")] public IActionResult List(string lang = "en_US", ulong seed = 0, int page = 1, int size = 10, double likes = 0, double reviews = 0) {
        if (!movies.Locales.ContainsKey(lang) || page is < 1 or > 100000 || (Limit > 0 && page > Limit) || size is < 1 or > 50 || !(likes is >= 0 and <= 10) || !(reviews is >= 0 and <= 10))
            return BadRequest(new { error = "Invalid parameters." });
        return Json(Enumerable.Range((page - 1) * size + 1, size).Select(n => movies.Create(lang, seed, n, likes, reviews)));
    }
    [HttpPost("/api/videos/{id}")] public IActionResult Render(string id) => movies.Find(id) is { } m ? Json(videos.Start(id, m)) : NotFound();
    [HttpGet("/api/videos/{id}")] public IActionResult Video(string id) => movies.Find(id) is { } ? Json(videos.Get(id)) : NotFound();
    [HttpGet("/api/trailers/{id}")] public IActionResult Trailer(string id) => movies.Find(id) is { } m ? Json(trailers.Create(id, m)) : NotFound();
}
