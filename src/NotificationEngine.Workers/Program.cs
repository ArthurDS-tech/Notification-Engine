using MassTransit;
using MongoDB.Driver;
using NotificationEngine.Application.Services;
using NotificationEngine.Domain.Interfaces;
using NotificationEngine.Infrastructure.Providers;
using NotificationEngine.Infrastructure.Repositories;
using NotificationEngine.Infrastructure.Services;
using NotificationEngine.Workers.Consumers;
using NotificationEngine.Workers.Services;
using Quartz;
using Serilog;
using SendGrid;

// Configura Serilog
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .WriteTo.File("logs/worker-.txt", rollingInterval: RollingInterval.Day)
    .CreateLogger();

var builder = Host.CreateApplicationBuilder(args);

// Configura Serilog
builder.Services.AddSerilog();

// Determina qual worker rodar baseado na env var
var workerType = Environment.GetEnvironmentVariable("WORKER_TYPE") ?? "All";
builder.Services.AddSingleton<WorkerTypeService>(sp => new WorkerTypeService(workerType));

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

// HTTP Client pra providers
builder.Services.AddHttpClient();

// Providers - registra todos, workers filtram por tipo
builder.Services.Configure<EmailProviderOptions>(
    builder.Configuration.GetSection(EmailProviderOptions.SectionName));
builder.Services.Configure<SmsProviderOptions>(
    builder.Configuration.GetSection(SmsProviderOptions.SectionName));
builder.Services.Configure<PushProviderOptions>(
    builder.Configuration.GetSection(PushProviderOptions.SectionName));
builder.Services.Configure<WebhookProviderOptions>(
    builder.Configuration.GetSection(WebhookProviderOptions.SectionName));

// SendGrid client
builder.Services.AddSingleton<ISendGridClient>(sp =>
{
    var apiKey = builder.Configuration["Providers:SendGrid:ApiKey"] ?? "mock-key";
    return new SendGridClient(apiKey);
});

builder.Services.AddScoped<INotificationProvider, EmailProvider>();
builder.Services.AddScoped<INotificationProvider, SmsProvider>();
builder.Services.AddScoped<INotificationProvider, PushProvider>();
builder.Services.AddScoped<INotificationProvider, WebhookProvider>();

// MassTransit com RabbitMQ
builder.Services.AddMassTransit(x =>
{
    // Registra consumers baseado no tipo de worker
    var workerTypeService = new WorkerTypeService(workerType);
    
    if (workerTypeService.ShouldRunConsumer("Email"))
        x.AddConsumer<EmailConsumer>();
    
    if (workerTypeService.ShouldRunConsumer("SMS"))
        x.AddConsumer<SmsConsumer>();
    
    if (workerTypeService.ShouldRunConsumer("Push"))
        x.AddConsumer<PushConsumer>();
    
    if (workerTypeService.ShouldRunConsumer("Webhook"))
        x.AddConsumer<WebhookConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        var rabbitConnectionString = builder.Configuration.GetConnectionString("RabbitMQ") 
            ?? "amqp://guest:guest@localhost:5672/";
        
        cfg.Host(rabbitConnectionString);

        // Configura filas com DLQ
        if (workerTypeService.ShouldRunConsumer("Email"))
        {
            cfg.ReceiveEndpoint("email-notifications", e =>
            {
                e.ConfigureConsumer<EmailConsumer>(context);
                e.UseMessageRetry(r => r.Exponential(3, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(2)));
                e.UseInMemoryOutbox(); // Garante at-least-once delivery
            });
        }

        if (workerTypeService.ShouldRunConsumer("SMS"))
        {
            cfg.ReceiveEndpoint("sms-notifications", e =>
            {
                e.ConfigureConsumer<SmsConsumer>(context);
                e.UseMessageRetry(r => r.Exponential(2, TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(5)));
                e.UseInMemoryOutbox();
            });
        }

        if (workerTypeService.ShouldRunConsumer("Push"))
        {
            cfg.ReceiveEndpoint("push-notifications", e =>
            {
                e.ConfigureConsumer<PushConsumer>(context);
                e.UseMessageRetry(r => r.Exponential(3, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(2)));
                e.UseInMemoryOutbox();
            });
        }

        if (workerTypeService.ShouldRunConsumer("Webhook"))
        {
            cfg.ReceiveEndpoint("webhook-notifications", e =>
            {
                e.ConfigureConsumer<WebhookConsumer>(context);
                e.UseMessageRetry(r => r.Exponential(5, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(120), TimeSpan.FromSeconds(3)));
                e.UseInMemoryOutbox();
            });
        }
    });
});

// Quartz.NET pra jobs agendados
builder.Services.AddQuartz(q =>
{
    q.UseMicrosoftDependencyInjection();
    
    // Job pra processar notificações agendadas
    q.AddJob<ScheduledNotificationJob>(opts => opts.WithIdentity("scheduled-notifications"));
    q.AddTrigger(opts => opts
        .ForJob("scheduled-notifications")
        .WithIdentity("scheduled-notifications-trigger")
        .WithCronSchedule("0 * * * * ?")); // A cada minuto

    // Job pra reprocessar DLQ
    q.AddJob<RetryFailedNotificationsJob>(opts => opts.WithIdentity("retry-failed"));
    q.AddTrigger(opts => opts
        .ForJob("retry-failed")
        .WithIdentity("retry-failed-trigger")
        .WithCronSchedule("0 */30 * * * ?")); // A cada 30 minutos
});

builder.Services.AddQuartzHostedService(q => q.WaitForJobsToComplete = true);

// Background services
builder.Services.AddHostedService<NotificationPollerService>();

var host = builder.Build();

// Seed templates básicos na primeira execução
using (var scope = host.Services.CreateScope())
{
    var templateRepo = scope.ServiceProvider.GetRequiredService<ITemplateRepository>();
    await SeedTemplatesAsync(templateRepo);
}

Log.Information("🚀 Notification Worker iniciado! Tipo: {WorkerType}", workerType);

await host.RunAsync();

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
        },
        new NotificationEngine.Domain.Entities.NotificationTemplate
        {
            Id = "push-reminder",
            Name = "Push de Lembrete",
            Channel = NotificationEngine.Domain.Entities.NotificationChannel.Push,
            Subject = "{{ title }}",
            Body = "{{ message }}",
            RequiredVariables = new List<string> { "title", "message" },
            ChannelConfig = new Dictionary<string, object>
            {
                { "icon", "notification" },
                { "sound", "default" },
                { "badge", 1 }
            },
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