using MedCore.Api.Entities;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

namespace MedCore.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager, IAntiforgery antiforgery) : ControllerBase
{
    public record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);

    [HttpPost("login")]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        if (!await antiforgery.IsRequestValidAsync(HttpContext)) return BadRequest();
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null || !user.IsActive) return Unauthorized();
        var result = await signInManager.PasswordSignInAsync(user, request.Password, false, true);
        return result.Succeeded ? Ok(new { user.FullName, Roles = await userManager.GetRolesAsync(user) }) : Unauthorized();
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        if (!await antiforgery.IsRequestValidAsync(HttpContext)) return BadRequest();
        await signInManager.SignOutAsync();
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Unauthorized();
        return Ok(new { user.FullName, Roles = await userManager.GetRolesAsync(user) });
    }
}
