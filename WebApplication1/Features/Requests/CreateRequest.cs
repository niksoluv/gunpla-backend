using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Wolverine.Attributes;
using Wolverine.Http;
using WolverineSqliteApp.Core.Database;

namespace WolverineSqliteApp.Features.Requests
{
    public record CreateSearchRequest
    {
        public string Name { get; init; }
        public decimal Price { get; init; }

        public class Validator : AbstractValidator<CreateSearchRequest>
        {
            public Validator()
            {
                RuleFor(x => x.Name).NotEmpty().WithMessage("Name is required.");
                RuleFor(x => x.Price).GreaterThan(0).WithMessage("Price must be greater than zero.");
            }
        }
    };
    public static class CreateItemHandler
    {
        public static async Task<ProblemDetails> Validate(CreateSearchRequest command, AppDbContext db, ILogger logger)
        {
            var existingItem = await db.SearchRequests.FirstOrDefaultAsync(i => i.Name == command.Name);
            if (existingItem != null)
            {
                return new ProblemDetails
                {
                    Detail = $"An item with the name '{command.Name}' already exists.",
                    Status = StatusCodes.Status409Conflict, // 409 is best for duplicates
                    Title = "Duplicate Item"
                };
            }
            return WolverineContinue.NoProblems;
        }
        [Transactional]
        [Tags("Requests")]
        [EndpointSummary("Create new request")]
        [WolverinePost("/requests/create")]
        public static async Task<(IResult, SearchRequest)> Handle(CreateSearchRequest command, AppDbContext db, ILogger logger, IDistributedCache cache)
        {
            var newRequest = new SearchRequest
            {
                Id = Guid.NewGuid(),
                Name = command.Name,
                MaxPrice = command.Price
            };

            db.SearchRequests.Add(newRequest);
            
            logger.LogInformation("Item {Id} added", newRequest.Id);
            await cache.RemoveAsync(CacheKeys.AllSearchRequests);
            return (Results.Created($"/items/{newRequest.Id}", newRequest), newRequest);
        }
    }
}
