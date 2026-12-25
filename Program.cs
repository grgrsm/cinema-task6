using MovieShowcase.Services;
// Loads .env; variables already set (for example on Render) win
if (File.Exists(".env"))
    foreach (var line in File.ReadLines(".env"))
        if (!line.TrimStart().StartsWith('#') && line.Split('=', 2) is [var key, var value] && Environment.GetEnvironmentVariable(key.Trim()) is null)
            Environment.SetEnvironmentVariable(key.Trim(), value.Trim().Trim('"'));
var b = WebApplication.CreateBuilder(args);
b.Services.AddControllersWithViews();
b.Services.AddSingleton<IMovieService, MovieService>();
b.Services.AddSingleton<TrailerService>();
b.Services.AddSingleton<VideoService>();
b.Services.AddHttpClient();
var app = b.Build();
Directory.CreateDirectory(Path.Combine(app.Environment.WebRootPath, "generated"));
app.UseStaticFiles();
app.MapControllers();
app.Run();
