using Microsoft.AspNetCore.Diagnostics;
using System.ComponentModel.DataAnnotations;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddOpenApi();

var app = builder.Build();

// 1️⃣ MIDDLEWARE PIPELINE ORDER:
// Error Handling → Authentication → Logging → Route Handlers

// 1️⃣ ERROR HANDLING MIDDLEWARE (FIRST - catches all unhandled exceptions)
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        context.Response.ContentType = "application/json";
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        
        var response = new { message = "An unexpected error occurred.", details = exception?.Message };
        await context.Response.WriteAsJsonAsync(response);
    });
});

app.UseHttpsRedirection();

// 2️⃣ AUTHENTICATION MIDDLEWARE (SECOND - validates tokens early, short-circuits on invalid tokens)
app.UseMiddleware<AuthenticationMiddleware>();

// 3️⃣ LOGGING MIDDLEWARE (LAST - logs all requests/responses after authentication)
app.UseMiddleware<LoggingMiddleware>();

var users = new List<User>
{
    new() { Id = 1, Name = "Alice Johnson", Email = "alice@example.com", Role = "Admin" },
    new() { Id = 2, Name = "Bob Smith", Email = "bob@example.com", Role = "User" }
};

// Create a Dictionary for O(1) lookups instead of O(n) FirstOrDefault calls
var userCache = new Dictionary<int, User>(users.ToDictionary(u => u.Id));

app.MapOpenApi();

// GET /users - with caching for better performance
app.MapGet("/users", () => 
{
    try 
    {
        return Results.Ok(users);
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { message = "Error retrieving users", error = ex.Message });
    }
});

// GET /users/{id} - using cache for O(1) lookup
app.MapGet("/users/{id:int}", (int id) =>
{
    try
    {
        if (id <= 0)
        {
            return Results.BadRequest(new { message = "User ID must be greater than 0" });
        }

        if (userCache.TryGetValue(id, out var user))
        {
            return Results.Ok(user);
        }

        return Results.NotFound(new { message = $"User with ID {id} not found" });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { message = "Error retrieving user", error = ex.Message });
    }
});

// POST /users - with comprehensive validation
app.MapPost("/users", (CreateUserRequest request) =>
{
    try
    {
        var validationResult = ValidateUserRequest(request.Name, request.Email, request.Role);
        if (validationResult is not null)
        {
            return Results.BadRequest(validationResult);
        }

        // Check for duplicate email
        if (users.Any(u => u.Email.Equals(request.Email, StringComparison.OrdinalIgnoreCase)))
        {
            return Results.BadRequest(new { message = "Email already exists" });
        }

        var user = new User
        {
            Id = users.Count > 0 ? users.Max(u => u.Id) + 1 : 1,
            Name = request.Name.Trim(),
            Email = request.Email.Trim().ToLower(),
            Role = request.Role.Trim()
        };

        users.Add(user);
        userCache[user.Id] = user;
        return Results.Created($"/users/{user.Id}", user);
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { message = "Error creating user", error = ex.Message });
    }
});

// PUT /users/{id} - with validation and cache update
app.MapPut("/users/{id:int}", (int id, UpdateUserRequest request) =>
{
    try
    {
        if (id <= 0)
        {
            return Results.BadRequest(new { message = "User ID must be greater than 0" });
        }

        var validationResult = ValidateUserRequest(request.Name, request.Email, request.Role);
        if (validationResult is not null)
        {
            return Results.BadRequest(validationResult);
        }

        if (!userCache.TryGetValue(id, out var user))
        {
            return Results.NotFound(new { message = $"User with ID {id} not found" });
        }

        // Check for duplicate email (excluding current user)
        if (users.Any(u => u.Id != id && u.Email.Equals(request.Email, StringComparison.OrdinalIgnoreCase)))
        {
            return Results.BadRequest(new { message = "Email already exists" });
        }

        user.Name = request.Name.Trim();
        user.Email = request.Email.Trim().ToLower();
        user.Role = request.Role.Trim();

        return Results.Ok(user);
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { message = "Error updating user", error = ex.Message });
    }
});

// DELETE /users/{id} - with cache invalidation
app.MapDelete("/users/{id:int}", (int id) =>
{
    try
    {
        if (id <= 0)
        {
            return Results.BadRequest(new { message = "User ID must be greater than 0" });
        }

        if (!userCache.TryGetValue(id, out var user))
        {
            return Results.NotFound(new { message = $"User with ID {id} not found" });
        }

        users.Remove(user);
        userCache.Remove(id);
        return Results.NoContent();
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { message = "Error deleting user", error = ex.Message });
    }
});

// Validation helper method
static Dictionary<string, string[]>? ValidateUserRequest(string name, string email, string role)
{
    var errors = new Dictionary<string, string[]>();

    if (string.IsNullOrWhiteSpace(name))
    {
        errors["name"] = new[] { "Name is required" };
    }
    else if (name.Length < 2 || name.Length > 100)
    {
        errors["name"] = new[] { "Name must be between 2 and 100 characters" };
    }

    if (string.IsNullOrWhiteSpace(email))
    {
        errors["email"] = new[] { "Email is required" };
    }
    else if (!IsValidEmail(email))
    {
        errors["email"] = new[] { "Invalid email format" };
    }

    if (string.IsNullOrWhiteSpace(role))
    {
        errors["role"] = new[] { "Role is required" };
    }
    else if (role.Length < 2 || role.Length > 50)
    {
        errors["role"] = new[] { "Role must be between 2 and 50 characters" };
    }

    return errors.Count > 0 ? errors : null;
}

// Email validation helper
static bool IsValidEmail(string email)
{
    try
    {
        var addr = new System.Net.Mail.MailAddress(email);
        return addr.Address == email.ToLower();
    }
    catch
    {
        return false;
    }
}

app.Run();

public record User
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
}

public record CreateUserRequest(
    [Required(ErrorMessage = "Name is required")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Name must be between 2 and 100 characters")]
    string Name,
    
    [Required(ErrorMessage = "Email is required")]
    [EmailAddress(ErrorMessage = "Invalid email format")]
    string Email,
    
    [Required(ErrorMessage = "Role is required")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "Role must be between 2 and 50 characters")]
    string Role);

public record UpdateUserRequest(
    [Required(ErrorMessage = "Name is required")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Name must be between 2 and 100 characters")]
    string Name,
    
    [Required(ErrorMessage = "Email is required")]
    [EmailAddress(ErrorMessage = "Invalid email format")]
    string Email,
    
    [Required(ErrorMessage = "Role is required")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "Role must be between 2 and 50 characters")]
    string Role);

// ============================================================================
// AUTHENTICATION MIDDLEWARE
// ============================================================================
// This middleware validates JWT tokens from the Authorization header.
// It short-circuits (returns 401) immediately on invalid tokens to save resources.
// Valid tokens are stored in HttpContext.Items["User"] for use in endpoints.
public class AuthenticationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<AuthenticationMiddleware> _logger;
    
    // Valid tokens for demo purposes (in production, use JWT validation)
    private static readonly HashSet<string> ValidTokens = new()
    {
        "token-alice-admin",
        "token-bob-user",
        "demo-token-123",
        "valid-jwt-token"
    };

    public AuthenticationMiddleware(RequestDelegate next, ILogger<AuthenticationMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Extract token from Authorization header
        var authHeader = context.Request.Headers.Authorization.ToString();
        
        if (string.IsNullOrWhiteSpace(authHeader))
        {
            _logger.LogWarning("Request without authorization header: {Path}", context.Request.Path);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new { message = "Authorization header missing", code = "MISSING_AUTH" });
            return;
        }

        // Extract Bearer token
        const string bearerScheme = "Bearer ";
        if (!authHeader.StartsWith(bearerScheme, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("Invalid authorization scheme: {Path}", context.Request.Path);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new { message = "Invalid authorization scheme. Use 'Bearer <token>'", code = "INVALID_SCHEME" });
            return;
        }

        var token = authHeader.Substring(bearerScheme.Length).Trim();

        // Validate token (short-circuit on invalid)
        if (!IsValidToken(token))
        {
            _logger.LogWarning("Invalid or expired token: {Path}", context.Request.Path);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new { message = "Invalid or expired token", code = "INVALID_TOKEN" });
            return;
        }

        // Token is valid - store user info in context for use in endpoints
        context.Items["User"] = ExtractUserFromToken(token);
        _logger.LogInformation("Token validated successfully for user: {User}", context.Items["User"]);

        // Continue to next middleware
        await _next(context);
    }

    private static bool IsValidToken(string token)
    {
        // Demo validation: check if token exists in valid list
        // In production, implement proper JWT validation here
        return !string.IsNullOrWhiteSpace(token) && ValidTokens.Contains(token);
    }

    private static string ExtractUserFromToken(string token)
    {
        // Demo extraction: return token name
        // In production, validate JWT signature and extract claims
        return token.Replace("token-", "").Replace("-token", "");
    }
}

// ============================================================================
// LOGGING MIDDLEWARE
// ============================================================================
// This middleware logs HTTP requests and responses, including:
// - Request path
// - HTTP method
// - Response status code
// - Response time
public class LoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<LoggingMiddleware> _logger;

    public LoggingMiddleware(RequestDelegate next, ILogger<LoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        
        // Log incoming request
        _logger.LogInformation(
            "→ REQUEST: {Method} {Path} | User: {User}",
            request.Method,
            request.Path,
            context.Items["User"] ?? "Anonymous"
        );

        // Capture original response body stream
        var originalBodyStream = context.Response.Body;
        using (var responseBody = new MemoryStream())
        {
            context.Response.Body = responseBody;

            // Track request start time
            var startTime = DateTime.UtcNow;

            try
            {
                // Call next middleware
                await _next(context);
            }
            finally
            {
                // Calculate response time
                var duration = DateTime.UtcNow - startTime;
                var statusCode = context.Response.StatusCode;

                // Log response
                _logger.LogInformation(
                    "← RESPONSE: {Method} {Path} | Status: {StatusCode} | Duration: {Duration}ms",
                    request.Method,
                    request.Path,
                    statusCode,
                    duration.TotalMilliseconds
                );

                // Copy response body back to original stream
                await responseBody.CopyToAsync(originalBodyStream);
            }
        }
    }
}
