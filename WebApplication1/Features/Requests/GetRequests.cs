using Wolverine.Http;
using WolverineSqliteApp.Core.Database;

namespace WolverineSqliteApp.Features.Requests
{
    public static class GetRequestsHandler
    {
        [Tags("Requests")]
        [EndpointSummary("Get all requests")]
        [WolverineGet("/requests")]
        public static async Task<IResult> Handle(IRequestQuery query)
        {
            var items = await query.GetAllAsync();

            return Results.Ok(items);
        }

        [Tags("Requests")]
        [EndpointSummary("Get request by id")]
        [WolverineGet("/requests/{id}")]
        public static async Task<IResult> Handle(string id, AppDbContext db, ILogger logger)
        {
            var item = await db.SearchRequests.FindAsync(Guid.Parse(id));
            if(item == null)
                return Results.NotFound();
            return Results.Ok(item);
        }
    }
}
