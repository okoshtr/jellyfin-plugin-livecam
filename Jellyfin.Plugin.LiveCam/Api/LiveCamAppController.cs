using System.IO;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.LiveCam.Api;

/// <summary>
/// The broadcast page outside the dashboard, for broadcasters who are not administrators. It only
/// serves static files; they use the visitor's Jellyfin sign-in for the protected API.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("LiveCam/App")]
public class LiveCamAppController : ControllerBase
{
    /// <summary>Gets the page.</summary>
    /// <returns>HTML.</returns>
    [HttpGet]
    public ActionResult GetPage() => Embedded("Web.app.html", "text/html");

    /// <summary>Gets the script that loads the page.</summary>
    /// <returns>JavaScript.</returns>
    [HttpGet("app.js")]
    public ActionResult GetLoader() => Embedded("Web.app.js", "text/javascript");

    /// <summary>Gets the form, shared with the dashboard page.</summary>
    /// <returns>HTML.</returns>
    [HttpGet("form.html")]
    public ActionResult GetForm() => Embedded("Web.broadcastPage.html", "text/html");

    /// <summary>Gets the broadcast logic, shared with the dashboard page.</summary>
    /// <returns>JavaScript.</returns>
    [HttpGet("broadcast.js")]
    public ActionResult GetScript() => Embedded("Web.broadcastPage.js", "text/javascript");

    private ActionResult Embedded(string name, string contentType)
    {
        Stream? stream = typeof(LiveCamAppController).Assembly.GetManifestResourceStream("Jellyfin.Plugin.LiveCam." + name);
        if (stream is null)
        {
            return NotFound();
        }

        // Always the version that belongs to the installed plugin.
        Response.Headers.CacheControl = "no-cache";
        return File(stream, contentType + "; charset=utf-8");
    }
}
