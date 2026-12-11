using CherryForge.Server;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<RoomRegistry>();
builder.Services.AddHostedService<RoomSweeper>();

var app = builder.Build();
app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(15) });
app.MapRoomEndpoints();
app.Run();

// so the tests can start the server in memory
public partial class Program;
