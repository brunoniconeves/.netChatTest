using Bot.Worker.Consumers;
using Bot.Worker.Infrastructure.Messaging;
using Bot.Worker.Stock;
using MassTransit;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.Configure<RabbitMqOptions>(builder.Configuration.GetSection("RabbitMQ"));

builder.Services.AddHttpClient<IStooqClient, StooqClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Stooq:BaseUrl"] ?? "https://stooq.com/");
    client.Timeout = TimeSpan.FromSeconds(5);
});

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<StockCommandRequestedConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        var opt = context.GetRequiredService<Microsoft.Extensions.Options.IOptions<RabbitMqOptions>>().Value;
        cfg.Host(opt.Host, opt.VirtualHost, h =>
        {
            h.Username(opt.Username);
            h.Password(opt.Password);
        });

        // Stable message topology (exchange/entity names) for cross-service compatibility.
        cfg.Message<Shared.Contracts.Stock.StockCommandRequestedV1>(m => m.SetEntityName("stock-command-requested-v1"));
        cfg.Message<Shared.Contracts.Stock.StockQuoteMessageV1>(m => m.SetEntityName("stock-quote-message-v1"));

        cfg.UseMessageRetry(r => r.Intervals(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(10)));

        // Explicit receive endpoint name for stable queue.
        cfg.ReceiveEndpoint("stock-command-requested-v1", e =>
        {
            e.ConfigureConsumer<StockCommandRequestedConsumer>(context);
        });
    });
});

var host = builder.Build();
host.Run();
