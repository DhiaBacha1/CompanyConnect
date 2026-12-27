using Microsoft.AspNetCore.Mvc;

namespace CompanyConnect.Api.Controllers;

// Turns the exceptions of the services into the right HTTP status, with a message for the user.
public static class ApiErrors
{
    public static async Task<IActionResult> RunAsync(this ControllerBase controller, Func<Task<IActionResult>> action)
    {
        try
        {
            return await action();
        }
        catch (ArgumentException ex)
        {
            return controller.BadRequest(new { error = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return controller.NotFound(new { error = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return controller.StatusCode(StatusCodes.Status403Forbidden, new { error = ex.Message });
        }
    }
}
