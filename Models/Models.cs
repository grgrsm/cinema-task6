namespace MovieShowcase.Models;
public record Review(string Text, string Author, string Outlet);
public record Movie(string Id, int Number, string Title, string Genre, string[] Cast, string Director, int ReleaseYear, int Runtime, string AgeRating, string Synopsis, int Likes, List<Review> Reviews);
