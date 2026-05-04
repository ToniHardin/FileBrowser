using Microsoft.AspNetCore.Http.Features;
using FileBrowser.Models;
using FileBrowser.Services;

namespace FileBrowser {
    public class Program {
        public static void Main(string[] args) {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.

            builder.Services.AddControllers();

            builder.Services.Configure<FileBrowserOptions>(
                builder.Configuration.GetSection("FileBrowser"));

            // Ensure service is registered
            builder.Services.AddSingleton<FilePathService>();

            builder.Services.Configure<FormOptions>(options =>
            {
                options.MultipartBodyLengthLimit = 50 * 1024 * 1024; // 50 MB
            });

            var app = builder.Build();

            // Configure the HTTP request pipeline.

            app.UseHttpsRedirection();

            app.UseStaticFiles();

            app.MapControllers();

            app.Run();
        }
    }
}