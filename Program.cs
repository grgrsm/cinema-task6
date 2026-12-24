using MovieShowcase.Services;
// Loads .env; variables already set (for example on Render) win
if (File.Exists(".env"))
    foreach (var line in File.ReadLines(".env"))
        if (!line.TrimStart().StartsWith('#') && line.Split('=', 2) is [var key, var value] && Environment.GetEnvironmentVariable(key.Trim()) is null)
            Environment.SetEnvironmentVariable(key.Trim(), value.Trim().Trim('"'));
if (args is ["generate", var what, ..]) {
    var generator = new Generator(new HttpClient { Timeout = TimeSpan.FromMinutes(3) }, Directory.GetCurrentDirectory());
    try {
        if (what == "data") await generator.DataAsync();
        else if (what == "clips") await generator.ClipsAsync(args.Length > 2 && int.TryParse(args[2], out var n) ? n : 3);
        else Console.Error.WriteLine("Use: generate data | clips [count]");
    } catch (Exception e) { Console.Error.WriteLine(e.Message); Environment.ExitCode = 1; }
    return;
}
var b = WebApplication.CreateBuilder(args);
b.Services.AddControllersWithViews();
b.Services.AddSingleton<IMovieService, MovieService>();
b.Services.AddSingleton<TrailerService>();
var app = b.Build();
app.UseStaticFiles();
app.MapControllers();
app.Run();
