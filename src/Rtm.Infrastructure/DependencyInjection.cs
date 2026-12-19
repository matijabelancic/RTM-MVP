using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Rtm.Infrastructure.Persistence;
using Rtm.Infrastructure.Queue;
using Rtm.Infrastructure.Storage;

namespace Rtm.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddRtmInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Rtm")
                               ?? throw new InvalidOperationException("Connection string 'Rtm' is not configured.");

        services.AddDbContext<RtmDbContext>(o => o
            // No EnableRetryOnFailure: the retrying strategy forbids the explicit transactions used by
            // VersionLocks and the work queue. Add retries per use case with CreateExecutionStrategy() if needed.
            .UseNpgsql(connectionString)
            .UseQueryTrackingBehavior(QueryTrackingBehavior.TrackAll));

        services.Configure<BlobStoreOptions>(configuration.GetSection(BlobStoreOptions.Section));
        services.Configure<SubmissionQueueOptions>(configuration.GetSection(SubmissionQueueOptions.Section));
        services.AddSingleton<IBlobStore, FileSystemBlobStore>();
        services.AddScoped<ISubmissionQueue, PostgresSubmissionQueue>();
        services.AddSingleton(TimeProvider.System);
        return services;
    }
}
