using ChatSupportSystem.Application.Common;
using ChatSupportSystem.Application.Interfaces;
using ChatSupportSystem.Application.Services;
using ChatSupportSystem.Infrastructure.BackgroundWorkers;
using ChatSupportSystem.Application.Storage;

var builder = WebApplication.CreateBuilder(args);
 
builder.Services.AddControllers(); 
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
 
builder.Services.AddSingleton<InMemoryStore>();
builder.Services.AddSingleton<IQueueService, QueueService>();
builder.Services.AddSingleton<IAssignmentService, AssignmentService>();
builder.Services.AddSingleton<ICapacityService, CapacityService>();
 
builder.Services.Configure<ChatSettings>(
    builder.Configuration.GetSection("ChatSettings"));
 
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
 
builder.Services.AddHostedService<QueueMonitorWorker>();
builder.Services.AddHostedService<AssignmentWorker>();

var app = builder.Build();
 
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "ChatSupportSystem API v1");
    });
}

app.UseHttpsRedirection();
 
app.MapControllers();

app.Run();  