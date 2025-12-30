using MassTransit;
using MongoDB.Driver;
using NotificationEngine.Application.Handlers;
using NotificationEngine.Application.Services;
using NotificationEngine.Domain.Interfaces;
using NotificationEngine.Infrastructure.Repositories;
using NotificationEngine.Infrastructure.Services;
using Serilog;

// Configura Serilog
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .WriteTo.File("logs/dashboard-.txt", rollingInterval: RollingInterval.Day)
    .CreateLogger();

var builder = WebApplication.CreateBuilder(args);

// Configura Serilog
builder.Host.UseSerilog();

// Add services to the container
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// CORS para desenvolvimento
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// MongoDB
var mongoConnectionString = builder.Configuration.GetConnectionString("MongoDB") 
    ?? throw new InvalidOperationException("MongoDB connection string não configurada");

builder.Services.AddSingleton<IMongoClient>(sp => new MongoClient(mongoConnectionString));
builder.Services.AddSingleton<IMongoDatabase>(sp => 
{
    var client = sp.GetRequiredService<IMongoClient>();
    return client.GetDatabase("notifications");
});

// Repositories
builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
builder.Services.AddScoped<ITemplateRepository, TemplateRepository>();

// Services
builder.Services.AddScoped<ITemplateEngine, LiquidTemplateEngine>();
builder.Services.AddScoped<NotificationService>();

// MediatR
builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(SendNotificationHandler).Assembly));

// MassTransit para enviar notificações
builder.Services.AddMassTransit(x =>
{
    x.UsingRabbitMq((context, cfg) =>
    {
        var rabbitConnectionString = builder.Configuration.GetConnectionString("RabbitMQ") 
            ?? "amqp://guest:guest@localhost:5672/";
        
        cfg.Host(rabbitConnectionString);
    });
});

// Health checks
builder.Services.AddHealthChecks()
    .AddMongoDb(mongoConnectionString, name: "mongodb");

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.UseCors("AllowAll");
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

// Health check endpoint
app.MapHealthChecks("/health");

// Seed templates básicos
using (var scope = app.Services.CreateScope())
{
    var templateRepo = scope.ServiceProvider.GetRequiredService<ITemplateRepository>();
    await SeedTemplatesAsync(templateRepo);
}

Log.Information("🚀 Dashboard API iniciada!");

app.Run();

/// <summary>
/// Cria templates básicos se não existirem
/// </summary>
static async Task SeedTemplatesAsync(ITemplateRepository templateRepo)
{
    var templates = new[]
    {
        new NotificationEngine.Domain.Entities.NotificationTemplate
        {
            Id = "welcome-email",
            Name = "Email de Boas-vindas",
            Channel = NotificationEngine.Domain.Entities.NotificationChannel.Email,
            Subject = "Bem-vindo, {{ userName }}!",
            Body = "Olá {{ userName }},\n\nSeja bem-vindo ao nosso sistema!\n\nAtenciosamente,\nEquipe",
            HtmlBody = "<h1>Bem-vindo, {{ userName }}!</h1><p>Olá {{ userName }},</p><p>Seja bem-vindo ao nosso sistema!</p><p>Atenciosamente,<br>Equipe</p>",
            RequiredVariables = new List<string> { "userName" },
            CreatedBy = "system"
        },
        new NotificationEngine.Domain.Entities.NotificationTemplate
        {
            Id = "order-confirmation-sms",
            Name = "SMS Confirmação de Pedido",
            Channel = NotificationEngine.Domain.Entities.NotificationChannel.SMS,
            Subject = "Pedido Confirmado",
            Body = "Seu pedido {{ orderId }} foi confirmado! Total: R$ {{ total }}. Obrigado!",
            RequiredVariables = new List<string> { "orderId", "total" },
            CreatedBy = "system"
        }
    };

    foreach (var template in templates)
    {
        if (!await templateRepo.ExistsAsync(template.Id))
        {
            await templateRepo.SaveAsync(template);
            Log.Information("Template {TemplateId} criado", template.Id);
        }
    }
}