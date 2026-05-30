using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Distributed;
using Wolverine.Attributes;
using Wolverine.Http;
using WolverineSqliteApp.Core.Database;

namespace WolverineSqliteApp.Features.Requests
{
    public record UpdateItem
    {
        public string Name { get; init; }
        public decimal Price { get; init; }

        public class Validator : AbstractValidator<UpdateItem>
        {
            public Validator()
            {
                RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required.");
                RuleFor(x => x.Price).GreaterThan(0).WithMessage("Price must be greater than zero.");
            }
        }
    };
    public static class UpdateItemHandler
    {
        public static ProblemDetails Validate(string id,UpdateItem command, AppDbContext db, ILogger logger)
        {
            if (!Guid.TryParse(id, out _))
            {
                return new ProblemDetails
                {
                    Detail = $"Guid {id} is not valid",
                    Status = StatusCodes.Status400BadRequest
                };
            }
            return WolverineContinue.NoProblems;
        }
        public static Task<SearchRequest?> LoadAsync(string id, AppDbContext db)
            => db.SearchRequests.FindAsync(Guid.Parse(id)).AsTask();

        [Transactional]
        [Tags("Requests")]
        [EndpointSummary("Update existing request")]
        [WolverinePut("/requests/{id}/update")]
        public static async Task<IResult> Handle(
            UpdateItem command,
            SearchRequest? target,
            AppDbContext db,
            ILogger logger,
            IDistributedCache cache)
        {
            if (target is null)
            {
                return Results.NotFound();
            }

            target.Name = command.Name;
            target.MaxPrice = command.Price;
            target.UpdatedAt = DateTime.UtcNow;

            logger.LogInformation("Item updated");
            await cache.RemoveAsync(CacheKeys.AllSearchRequests);
            return Results.Ok(target);
        }
    }
}
