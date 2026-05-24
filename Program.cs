using System.Diagnostics;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
});

var app = builder.Build();

app.Use(async (context, next) =>
{
    context.Response.Headers.AccessControlAllowOrigin = "*";
    context.Response.Headers.AccessControlAllowMethods = "POST, OPTIONS";
    context.Response.Headers.AccessControlAllowHeaders = "Content-Type";

    if (context.Request.Method == HttpMethods.Options)
    {
        context.Response.StatusCode = StatusCodes.Status204NoContent;
        return;
    }

    await next();
});

app.MapGet("/", () => Results.Json(new { ok = true, service = "C# Academy private compiler API" }));

app.MapPost("/api/compile", async (CompileRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.Code))
        return Results.BadRequest(new CompileResponse(Error: "No code was provided."));

    if (request.Code.Length > 20_000)
        return Results.BadRequest(new CompileResponse(Error: "Code is too large."));

    var workDir = Path.Combine(Path.GetTempPath(), "csharp-academy-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(workDir);

    try
    {
        await File.WriteAllTextAsync(Path.Combine(workDir, "StudentApp.csproj"), """
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net8.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
""");

        await File.WriteAllTextAsync(Path.Combine(workDir, "Program.cs"), request.Code);

        var build = await RunProcess("dotnet", "build --nologo", workDir, 12_000);
        if (build.ExitCode != 0)
        {
            return Results.Json(new CompileResponse(
                Stdout: build.Stdout,
                Compile: Trim(build.Stderr + build.Stdout),
                Engine: ".NET 8 private API"
            ));
        }

        var run = await RunProcess("dotnet", "run --no-build --nologo", workDir, 5_000);
        return Results.Json(new CompileResponse(
            Stdout: Trim(run.Stdout),
            Stderr: Trim(run.Stderr),
            Compile: "",
            Engine: ".NET 8 private API"
        ));
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
    finally
    {
        try { Directory.Delete(workDir, recursive: true); } catch { }
    }
});

app.Run();

static async Task<ProcessResult> RunProcess(string fileName, string arguments, string workingDirectory, int timeoutMs)
{
    using var process = new Process();
    process.StartInfo = new ProcessStartInfo
    {
        FileName = fileName,
        Arguments = arguments,
        WorkingDirectory = workingDirectory,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
        CreateNoWindow = true
    };

    process.Start();

    var stdoutTask = process.StandardOutput.ReadToEndAsync();
    var stderrTask = process.StandardError.ReadToEndAsync();

    var completed = await Task.WhenAny(process.WaitForExitAsync(), Task.Delay(timeoutMs));
    if (completed != process.WaitForExitAsync() && !process.HasExited)
    {
        try { process.Kill(entireProcessTree: true); } catch { }
        return new ProcessResult(-1, await stdoutTask, "Execution timed out.");
    }

    return new ProcessResult(process.ExitCode, await stdoutTask, await stderrTask);
}

static string Trim(string? value)
{
    const int max = 12_000;
    var text = value?.Trim() ?? "";
    return text.Length <= max ? text : text[..max] + "\n...[truncated]";
}

public sealed record CompileRequest(string Code);
public sealed record CompileResponse(string? Stdout = null, string? Stderr = null, string? Compile = null, string? Engine = null, string? Error = null);
public sealed record ProcessResult(int ExitCode, string Stdout, string Stderr);
