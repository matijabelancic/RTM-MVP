using Microsoft.EntityFrameworkCore;
using Rtm.Api.Contracts;
using Rtm.Api.Hosting;
using Rtm.Domain.Common;
using Rtm.Domain.Dictionary;
using Rtm.Infrastructure.Persistence;

namespace Rtm.Api.Endpoints;

public static class DictionaryEndpoints
{
    public static IEndpointRouteBuilder MapDictionaryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/dictionary").WithTags("Dictionary").RequireAuthorization(Policies.Designer);

        group.MapGet("/code-lists", async (RtmDbContext db, CancellationToken ct) =>
            (await db.CodeLists.AsNoTracking().OrderBy(c => c.Code).ToListAsync(ct)).Select(c => c.ToDto()));

        group.MapGet("/code-lists/{code}", async (string code, RtmDbContext db, CancellationToken ct) =>
            await db.CodeLists.AsNoTracking().FirstOrDefaultAsync(c => c.Code == code, ct) is { } list
                ? Results.Ok(list.ToDto())
                : Results.NotFound());

        group.MapPost("/code-lists", async (CreateCodeListRequest request, RtmDbContext db, CancellationToken ct) =>
        {
            var list = new CodeList(request.Code, request.Name);
            foreach (var item in request.Items ?? [])
            {
                list.AddItem(item.Code, item.Label, item.ValidFrom, item.ValidTo);
            }

            db.CodeLists.Add(list);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/dictionary/code-lists/{list.Code}", list.ToDto());
        });

        group.MapPost("/code-lists/{code}/items", async (string code, CodeListItemDto item, RtmDbContext db, CancellationToken ct) =>
        {
            var list = await db.CodeLists.FirstOrDefaultAsync(c => c.Code == code, ct)
                       ?? throw new KeyNotFoundException($"Code list {code} not found.");
            list.AddItem(item.Code, item.Label, item.ValidFrom, item.ValidTo);
            await db.SaveChangesAsync(ct);
            return Results.Ok(list.ToDto());
        });

        group.MapPost("/code-lists/{code}/items/{itemCode}/retire", async (string code, string itemCode, RetireItemRequest request, RtmDbContext db, CancellationToken ct) =>
        {
            var list = await db.CodeLists.FirstOrDefaultAsync(c => c.Code == code, ct)
                       ?? throw new KeyNotFoundException($"Code list {code} not found.");
            list.RetireItem(itemCode, request.LastValidDay);
            await db.SaveChangesAsync(ct);
            return Results.Ok(list.ToDto());
        });

        group.MapGet("/dimensions", async (RtmDbContext db, CancellationToken ct) =>
            await db.Dimensions.AsNoTracking().OrderBy(d => d.Code).ToListAsync(ct));

        group.MapPost("/dimensions", async (CreateDimensionRequest request, RtmDbContext db, CancellationToken ct) =>
        {
            var dimension = request.Kind == DimensionKind.Explicit
                ? Dimension.Explicit(request.Code, request.Name, request.CodeListCode ?? throw new DomainException("codeListCode is required for an explicit dimension."))
                : Dimension.Typed(request.Code, request.Name, request.TypedDataType ?? throw new DomainException("typedDataType is required for a typed dimension."));
            if (dimension.Kind == DimensionKind.Explicit && !await db.CodeLists.AnyAsync(c => c.Code == dimension.CodeListCode, ct))
            {
                throw new DomainException($"Code list {dimension.CodeListCode} does not exist.");
            }

            db.Dimensions.Add(dimension);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/dictionary/dimensions/{dimension.Code}", dimension);
        });

        group.MapGet("/metrics", async (RtmDbContext db, CancellationToken ct) =>
            await db.Metrics.AsNoTracking().OrderBy(m => m.Code).ToListAsync(ct));

        group.MapPost("/metrics", async (CreateMetricRequest request, RtmDbContext db, CancellationToken ct) =>
        {
            var metric = new Metric(request.Code, request.Name, request.DataType);
            db.Metrics.Add(metric);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/dictionary/metrics/{metric.Code}", metric);
        });

        return app;
    }
}
