using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using MySql.Data.MySqlClient;
;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var cs = builder.Configuration.GetConnectionString("Default")
         ?? throw new InvalidOperationException("ConnectionStrings:Default missing");

var tokenKey = Encoding.UTF8.GetBytes(builder.Configuration["Token:Secret"]
         ?? throw new InvalidOperationException("Token:Secret missing"));
var tokenLifetime = TimeSpan.FromHours(
    int.Parse(builder.Configuration["Token:LifetimeHours"] ?? "12"));

var app = builder.Build();
app.UseSwagger();
app.UseSwaggerUI();

// ---------- helpers ----------

MySqlConnection Open() { var c = new MySqlConnection(cs); c.Open(); return c; }

string Sign(string payload)
{
    using var h = new HMACSHA256(tokenKey);
    // Вызываем метод с байтами
    return B64Bytes(h.ComputeHash(Encoding.UTF8.GetBytes(payload)));
}

// Отдельные имена для разных типов
string B64Bytes(byte[] b) => Convert.ToBase64String(b).Replace('+', '-').Replace('/', '_').TrimEnd('=');
string B64String(string s) => B64Bytes(Encoding.UTF8.GetBytes(s));

string FromB64(string s)
{
    s = s.Replace('-', '+').Replace('_', '/');
    s += (s.Length % 4) switch { 2 => "==", 3 => "=", _ => "" };
    return Encoding.UTF8.GetString(Convert.FromBase64String(s));
}

string CreateToken(int userId, string status)
{
    var exp = DateTimeOffset.UtcNow.Add(tokenLifetime).ToUnixTimeSeconds();
    var payload = $"{userId}|{status}|{exp}";
    // Теперь используем B64String для строки
    return $"{B64String(payload)}.{Sign(payload)}";
}


(int userId, string status)? ValidateToken(string token)
{
    var parts = token.Split('.');
    if (parts.Length != 2) return null;
    var payload = FromB64(parts[0]);
    if (Sign(payload) != parts[1]) return null;
    var f = payload.Split('|');
    if (f.Length != 3 || !long.TryParse(f[2], out var exp)) return null;
    if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() > exp) return null;
    return (int.Parse(f[0]), f[1]);
}

// Возвращает (userId, status) или null
(int userId, string status)? AuthUser(HttpContext ctx)
{
    var header = ctx.Request.Headers.Authorization.FirstOrDefault();
    if (header?.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) != true) return null;
    return ValidateToken(header["Bearer ".Length..]);
}

bool IsAdmin(string status) => status is "Admin" or "SuperAdmin";

string HashPassword(string password)
{
    var salt = RandomNumberGenerator.GetBytes(16);
    var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
    return $"{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
}

bool VerifyPassword(string password, string stored)
{
    var parts = stored.Split('.');
    if (parts.Length != 2) return false;
    try
    {
        var salt = Convert.FromBase64String(parts[0]);
        var expected = Convert.FromBase64String(parts[1]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
    catch { return false; }
}

IResult Unauthorized() => Results.Json(new { error = "Требуется авторизация" }, statusCode: 401);
IResult Forbidden() => Results.Json(new { error = "Недостаточно прав" }, statusCode: 403);

// ---------- AUTH ----------

app.MapPost("/api/auth/login", (LoginRequest req) =>
{
    using var conn = Open();
    using var cmd = new MySqlCommand(
        "SELECT Id, PasswordHash, UserStatus FROM users WHERE UserName = @u LIMIT 1", conn);
    cmd.Parameters.AddWithValue("@u", req.UserName);

    using var r = cmd.ExecuteReader();
    if (!r.Read()) return Results.Unauthorized();

    var id = r.GetInt32("Id");
    var hash = r.GetString("PasswordHash");
    var status = r.GetString("UserStatus");

    if (!VerifyPassword(req.Password, hash)) return Results.Unauthorized();

    return Results.Ok(new LoginResponse(CreateToken(id, status), id, status));
});

// ---------- NOTES ----------

app.MapGet("/api/notes", (HttpContext ctx) =>
{
    if (AuthUser(ctx) is not var (userId, status)) return Unauthorized();
    var admin = IsAdmin(status);

    var sql = admin
        ? "SELECT Id, Title, Content, UserId, CreatedAt FROM notes ORDER BY Id DESC"
        : "SELECT Id, Title, Content, UserId, CreatedAt FROM notes WHERE UserId = @u ORDER BY Id DESC";

    var list = new List<object>();
    using var conn = Open();
    using var cmd = new MySqlCommand(sql, conn);
    if (!admin) cmd.Parameters.AddWithValue("@u", userId);

    using var r = cmd.ExecuteReader();
    while (r.Read())
        list.Add(new
        {
            id = r.GetInt32("Id"),
            title = r.GetString("Title"),
            content = r.GetString("Content"),
            userId = r.GetInt32("UserId"),
            createdAt = r.GetDateTime("CreatedAt")
        });
    return Results.Ok(list);
});

app.MapPost("/api/notes", (CreateNoteRequest req, HttpContext ctx) =>
{
    if (AuthUser(ctx) is not var (userId, _)) return Unauthorized();
    if (string.IsNullOrWhiteSpace(req.Title) || string.IsNullOrWhiteSpace(req.Content))
        return Results.BadRequest(new { error = "Заполните заголовок и текст заметки" });

    using var conn = Open();
    using var cmd = new MySqlCommand(
        @"INSERT INTO notes (Title, Content, UserId, CreatedAt)
          VALUES (@t, @c, @u, @d); SELECT LAST_INSERT_ID();", conn);
    cmd.Parameters.AddWithValue("@t", req.Title.Trim());
    cmd.Parameters.AddWithValue("@c", req.Content.Trim());
    cmd.Parameters.AddWithValue("@u", userId);
    cmd.Parameters.AddWithValue("@d", DateTime.Now.Date);

    var newId = Convert.ToInt32(cmd.ExecuteScalar());
    return Results.Created($"/api/notes/{newId}", new { id = newId });
});

app.MapDelete("/api/notes/{id:int}", (int id, HttpContext ctx) =>
{
    if (AuthUser(ctx) is not var (userId, status)) return Unauthorized();
    var admin = IsAdmin(status);

    using var conn = Open();
    using var cmd = admin
        ? new MySqlCommand("DELETE FROM notes WHERE Id = @id", conn)
        : new MySqlCommand("DELETE FROM notes WHERE Id = @id AND UserId = @u", conn);
    cmd.Parameters.AddWithValue("@id", id);
    if (!admin) cmd.Parameters.AddWithValue("@u", userId);

    return cmd.ExecuteNonQuery() == 0
        ? Results.NotFound(new { error = "Заметка не найдена" })
        : Results.NoContent();
});

// ---------- USERS (только админ) ----------

app.MapGet("/api/users", (HttpContext ctx) =>
{
    if (AuthUser(ctx) is not var (_, status)) return Unauthorized();
    if (!IsAdmin(status)) return Forbidden();

    var list = new List<object>();
    using var conn = Open();
    using var cmd = new MySqlCommand("SELECT Id, UserName, UserStatus FROM users ORDER BY Id", conn);
    using var r = cmd.ExecuteReader();
    while (r.Read())
        list.Add(new
        {
            id = r.GetInt32("Id"),
            userName = r.GetString("UserName"),
            userStatus = r.GetString("UserStatus")
        });
    return Results.Ok(list);
});

app.MapPost("/api/users", (CreateUserRequest req, HttpContext ctx) =>
{
    if (AuthUser(ctx) is not var (_, status)) return Unauthorized();
    if (!IsAdmin(status)) return Forbidden();

    string[] allowed = { "User", "Admin", "SuperAdmin" };
    if (!allowed.Contains(req.UserStatus))
        return Results.BadRequest(new { error = "Недопустимый статус" });

    using var conn = Open();
    using var cmd = new MySqlCommand(
        @"INSERT INTO users (UserName, PasswordHash, UserStatus)
          VALUES (@n, @h, @s); SELECT LAST_INSERT_ID();", conn);
    cmd.Parameters.AddWithValue("@n", req.UserName.Trim());
    cmd.Parameters.AddWithValue("@h", HashPassword(req.Password));
    cmd.Parameters.AddWithValue("@s", req.UserStatus);

    try
    {
        var id = Convert.ToInt32(cmd.ExecuteScalar());
        return Results.Created($"/api/users/{id}", new { id });
    }
    catch (MySqlException ex) when (ex.Number == 1062)
    {
        return Results.Conflict(new { error = "Пользователь с таким логином уже существует" });
    }
});

app.MapDelete("/api/users/{userName}", (string userName, HttpContext ctx) =>
{
    if (AuthUser(ctx) is not var (_, status)) return Unauthorized();
    if (!IsAdmin(status)) return Forbidden();

    using var conn = Open();
    using var cmd = new MySqlCommand("DELETE FROM users WHERE UserName = @n", conn);
    cmd.Parameters.AddWithValue("@n", userName);
    return cmd.ExecuteNonQuery() == 0
        ? Results.NotFound(new { error = "Пользователь не найден" })
        : Results.NoContent();
});

app.Run();

// ---------- DTO ----------

public record LoginRequest([Required] string UserName, [Required] string Password);
public record LoginResponse(string Token, int UserId, string UserStatus);
public record CreateNoteRequest(
    [Required, MinLength(1)] string Title,
    [Required, MinLength(1)] string Content);
public record CreateUserRequest(
    [Required] string UserName,
    [Required, MinLength(6)] string Password,
    [Required] string UserStatus);