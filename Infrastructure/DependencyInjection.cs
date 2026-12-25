using Application.Interfaces;
using Application.Interfaces.Agent;
using Infrastructure.Cleanup;
using Infrastructure.Data;
using Infrastructure.Options;
using Infrastructure.Repositories;
using Infrastructure.Repositories.Agent;
using Infrastructure.Services;
using Infrastructure.Services.Agent;
using Infrastructure.Services.IpInfo;
using Infrastructure.Services.Payment;
using Infrastructure.Services.Payment.Strategies;
using Infrastructure.UnitOfWork;
using IPinfo;
using IPinfo.Apis;
using Microsoft.Agents.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenAI;
using System.ClientModel;
using System.ComponentModel;
using System.Net.Http;


namespace Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection Extension(this IServiceCollection services, IConfiguration configuration)
    {
        var password = Environment.GetEnvironmentVariable("DB_PASSWORD");

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrEmpty(password))
        {
            connectionString += $";Password={password}";
        }
        else
        {
            throw new InvalidOperationException(
    "Password not found. Set DB_PASSWORD environment variable.");
        }

        services.AddDbContext<AppDbContext>(options => // PostgreSQL
        options.UseNpgsql(connectionString,
            b => b.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName)));

        // JWT options are read from the combined configuration (JWT__KEY env var,
        // appsettings.json, user-secrets). JwtOptions.Load validates the key at startup.
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));

        // Current request
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentRequestService, CurrentRequestService>();

        
        services.AddScoped<IDeviceInfoService, DeviceInfoService>();

        services.AddScoped<ICartRepository, CartRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IJwtService, JwtService>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IPasswordHasher, PasswordHasher>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IReviewRepository, ReviewRepository>();
        services.AddScoped<IUnitOfWork, Infrastructure.UnitOfWork.UnitOfWork>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IFavoriteRepository, FavoriteRepository>();
        services.AddScoped<IPasswordResetRepository, PasswordResetRepository>();
        services.AddScoped<IPasswordResetService, PasswordResetService>();


        //service
        services.AddScoped<IFileStorageService, LocalFileStorageService>();

        // Cache
        services.AddSingleton<ICacheService, MemoryCacheService>();

        // EmailToken generator
        services.AddScoped<ITokenGenerator, TokenGenerator>();

        // Payment
        // Strategy Pattern
        // ✅ Регистрируем стратегии
        services.AddScoped<IPaymentStrategy, CardPaymentStrategy>();
        services.AddScoped<IPaymentStrategy, GooglePayPaymentStrategy>();
        services.AddScoped<IPaymentStrategy, ApplePayPaymentStrategy>();
        services.AddScoped<IPaymentStrategy, SBPPaymentStrategy>();

        // ✅ Регистрируем фабрику и сервис
        services.AddScoped<IPaymentStrategyFactory, PaymentStrategyFactory>();
        services.AddScoped<IPaymentService, PaymentService>();


        // 1
        // Регистрация
        services.AddScoped<IEmailService, EmailService>();
        services.ConfigureOptions<SmtpSettingsConfigureOptions>();


        // фоновые сервисы for email
        // 1. Очередь - Singleton
        services.AddSingleton<IEmailBackgroundTaskQueue, EmailBackgroundTaskQueue>();

        // 2. Сервис - Singleton
        services.AddSingleton<EmailBackgroundService>();
        services.AddScoped<IEmailTemplateService, EmailTemplateService>();

        // 3. Интерфейс для инъекции в handlers
        services.AddSingleton<IEmailBackgroundService>(provider =>
            provider.GetRequiredService<EmailBackgroundService>());

        // 4. Регистрация как HostedService
        services.AddHostedService(provider =>
            provider.GetRequiredService<EmailBackgroundService>());


        // ✅ Background Cleanup tasks
        services.AddScoped<ICleanupTask, PasswordResetCodesCleanupTask>();
        services.AddScoped<ICleanupTask, ExpiredOrdersCleanupTask>();
        services.AddScoped<ICleanupTask, ExpiredAgentConversationsCleanupTask>();

        // ✅ Планировщик
        services.AddHostedService<CleanupBackgroundService>();


        services.ConfigureOptions<IpInfoOptionsConfigureOptions>();

        // ✅ HttpClientFactory с настройками
        // Location
        services.AddHttpClient<ILocationService, IpInfoLocationService>(
            (sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<IpInfoOptions>>().Value;

                client.BaseAddress = new Uri(options.BaseUrl);
                client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
                client.DefaultRequestHeaders.Add("Accept", "application/json");
                client.DefaultRequestHeaders.Add("User-Agent", "ArtWebStore/1.0");
            });

        // for service deleting orders
        services.Configure<ExpiredOrdersOptions>(
            configuration.GetSection(ExpiredOrdersOptions.SectionName));


        var groqApiKey = configuration["GROQ_API_KEY"];
        if (configuration.GetValue("Agent:Enabled", true) && !string.IsNullOrWhiteSpace(groqApiKey))
        {
            services.AddSingleton<IChatClient>(_ => new OpenAIClient(
                new ApiKeyCredential(groqApiKey),
                new OpenAIClientOptions { Endpoint = new Uri("https://api.groq.com/openai/v1") })
                .GetChatClient("openai/gpt-oss-120b")
                .AsIChatClient());

            services.AddSingleton<ShopTools>();
            services.AddSingleton<AIAgent>(sp =>
            {
                var tools = sp.GetRequiredService<ShopTools>();
                return sp.GetRequiredService<IChatClient>().AsAIAgent(
                    instructions: "Ты — полезный ассистент в интернет-магазине.",
                    tools: [
                        AIFunctionFactory.Create(tools.GetAllProductsAsync),
                        AIFunctionFactory.Create(tools.SearchProductsAsync),
                        AIFunctionFactory.Create(tools.GetProductByIdAsync),
                        AIFunctionFactory.Create(tools.GetCategoriesAsync)
                    ]);
            });
        }

        services.AddSingleton<IAgentResponder, AgentResponder>();
        services.AddScoped<AgentService>();

        services.AddScoped<IAgentMessageRepository, AgentMessageRepository>();
        services.AddScoped<IAgentConversationRepository, AgentConversationRepository>();

        services.Configure<AgentOptions>(
            configuration.GetSection(AgentOptions.SectionName));



        return services;
    }
}
