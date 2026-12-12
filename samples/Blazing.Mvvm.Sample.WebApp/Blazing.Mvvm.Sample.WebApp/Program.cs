using Blazing.Mvvm;
using Blazing.Mvvm.Sample.Shared.Data;
using Blazing.Mvvm.Sample.Shared.Services;
using Blazing.Mvvm.Sample.WebApp.Components;
using Blazing.Mvvm.Sample.WebApp.Data;
using CommunityToolkit.Mvvm.Messaging;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents();

builder.Services.AddSingleton<IWeatherService, ServerWeatherService>();
builder.Services.AddSingleton<IUsersService, ServerUsersService>();
builder.Services.AddSingleton<IPostsService, ServerPostsService>();
builder.Services.AddSingleton<IMessenger>(_ => WeakReferenceMessenger.Default);

// Add Blazing.Mvvm
builder.Services.AddMvvm(options =>
{
    options.HostingModelType = BlazorHostingModelType.WebApp;
    options.ParameterResolutionMode = ParameterResolutionMode.ViewAndViewModel;
    
    // Register Shared ViewModels
    options.RegisterViewModelsFromAssembly(typeof(Blazing.Mvvm.Sample.Shared.ViewModels.MainLayoutViewModel).Assembly);
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
#if !NET11_0_OR_GREATER
    // ASP.NET Core 11 makes this obsolete (ASPDEPR011): the IDE launches WebAssembly debugging directly
    app.UseWebAssemblyDebugging();
#endif
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseAntiforgery();

// From .NET 10 the framework scripts, such as blazor.web.js, are served only through the static asset endpoints
app.MapStaticAssets();
app.MapRazorComponents<App>()
.AddInteractiveServerRenderMode()
.AddInteractiveWebAssemblyRenderMode()
.AddAdditionalAssemblies(typeof(Blazing.Mvvm.Sample.Shared.Pages.Index).Assembly);

app.MapGet("/api/weatherforecast", (IWeatherService weatherService, CancellationToken cancellationToken)
    => weatherService.GetForecastAsync(cancellationToken));

app.MapGet("/api/users", (IUsersService usersService) 
    => usersService.GetAllUsersAsync());

app.MapGet("/api/users/{userId}", (string userId, IUsersService usersService) 
    => usersService.GetUserByIdAsync(userId));

app.MapGet("/api/users/{userId}/posts", (string userId, IPostsService postsService) 
    => postsService.GetPostsByUserIdAsync(userId));

app.MapGet("/api/users/{userId}/posts/{postId}", (string userId, string postId, IPostsService postsService) 
    => postsService.GetPostByIdAsync(userId, postId));

await app.RunAsync();