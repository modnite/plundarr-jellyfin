using System;
using System.Linq;
using System.Net.Mime;
using System.Threading.Tasks;
using Jellyfin.Api.Constants;
using MediaBrowser.Controller.Net;
using MediaBrowser.Model.Dlna;
using MediaBrowser.Model.MediaInfo;
using MediaBrowser.Model.Session;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Jellyfin.Api.Attributes;

/// <summary>
/// What a request means for the places of an account that only so many may watch with at once.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class WatchPlaceAttribute : ActionFilterAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="WatchPlaceAttribute"/> class.
    /// </summary>
    /// <param name="step">What the request means.</param>
    public WatchPlaceAttribute(WatchStep step)
    {
        Step = step;
    }

    /// <summary>
    /// Gets what the request means.
    /// </summary>
    public WatchStep Step { get; }

    /// <inheritdoc />
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (context.HttpContext.Items[WatchLimit.Key] is not Watcher who)
        {
            return;
        }

        var now = DateTime.UtcNow;
        var report = context.ActionArguments.Values.OfType<PlaybackProgressInfo>().FirstOrDefault();
        var paused = report?.IsPaused ?? (context.ActionArguments.TryGetValue("isPaused", out var p) ? p as bool? : null);
        try
        {
            switch (Step)
            {
                case WatchStep.Ask:
                    WatchLimit.Ask(who, now);
                    break;
                case WatchStep.Fetch:
                    var done = WatchLimit.Fetch(who, now);
                    context.HttpContext.Response.OnCompleted(() =>
                    {
                        done(DateTime.UtcNow);
                        return Task.CompletedTask;
                    });
                    break;
                case WatchStep.Start:
                    WatchLimit.Start(who, paused ?? false, now);
                    break;
                case WatchStep.Progress:
                    WatchLimit.Progress(who, paused, now);
                    break;
                case WatchStep.Stop:
                    WatchLimit.Stop(who, now);
                    break;
            }
        }
        catch (WatchLimitException full)
        {
            // Plundarr shows the message. Jellyfin's own apps have a message of their own for this code.
            var client = context.HttpContext.User.FindFirst(InternalClaimTypes.Client)?.Value;
            context.Result = Step == WatchStep.Ask && !string.Equals(client, "Plundarr", StringComparison.Ordinal)
                ? new OkObjectResult(new PlaybackInfoResponse { ErrorCode = PlaybackErrorCode.RateLimitExceeded })
                : new ContentResult { StatusCode = StatusCodes.Status403Forbidden, Content = full.Message, ContentType = MediaTypeNames.Text.Plain };
        }
    }
}
