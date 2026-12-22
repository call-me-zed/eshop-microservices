using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.Logging;

namespace BuildingBlocks.Behaviors
{
    public class LoggingBehaviors<TRequest, TResponse>(ILogger<LoggingBehaviors<TRequest, TResponse>> logger)
     : IPipelineBehavior<TRequest, TResponse>
     where TRequest : notnull
    {
        public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        {
            logger.LogInformation("[START] Handle request = {RequestName} - response = {ResponseName}: {@Request}", typeof(TRequest).Name, typeof(TResponse).Name, request);
            var timer = new Stopwatch();
            timer.Start();

            var response = await next();

            timer.Stop();
            var timeTaken = timer.Elapsed;
            if (timeTaken.Seconds > 3)
            {
                logger.LogWarning("[PERFORMANCE] Handle request = {RequestName} - response = {ResponseName} took {TimeTaken} ms: {@Request}", typeof(TRequest).Name, typeof(TResponse).Name, timeTaken, request);
            }

            logger.LogInformation("[END] Handle request = {RequestName} - response = {ResponseName}: {@Response}", typeof(TRequest).Name, typeof(TResponse).Name, response);

            return response;
        }
    }
}