using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Bit.Bsync.Samples.Tasks.Server;

/// <summary>Builds the sample server (also used by its automated test).</summary>
public static class TasksServer
{
    public static async Task<WebApplication> BuildAsync(string[] args, Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        configure?.Invoke(builder);
        var connectionString = builder.Configuration.GetConnectionString("Tasks")
            ?? throw new InvalidOperationException("Set ConnectionStrings:Tasks to the application's SQL Server database.");

        // Development sign-in (POST /api/token below) issues a token for any user and tenant: whoever reaches the server
        // can act as anyone. It is on only in the Development environment, or when Tasks:DevelopmentTokens is set to true
        // explicitly (the automated tests do); never turn it on in production. Replace it, and the key below, with your
        // identity provider: AddJwtBearer(options => options.Authority = "https://login.example.com/") validates its tokens.
        var developmentTokens = builder.Configuration.GetValue<bool?>("Tasks:DevelopmentTokens") ?? builder.Environment.IsDevelopment();

        // The key that signs and validates the tokens: Tasks:SigningKey (at least 32 bytes, kept in a secret store or user
        // secrets, never in source control) or, for development tokens only, a random key of this process, so tokens end
        // with it and no key is shared by every copy of this sample.
        var signingKey = new SymmetricSecurityKey(builder.Configuration["Tasks:SigningKey"] is { Length: > 0 } configured
            ? Encoding.UTF8.GetByteCount(configured) >= 32
                ? Encoding.UTF8.GetBytes(configured)
                : throw new InvalidOperationException("Tasks:SigningKey must be at least 32 bytes long.")
            : developmentTokens
                ? RandomNumberGenerator.GetBytes(32)
                : throw new InvalidOperationException("Set Tasks:SigningKey, or validate the tokens of your identity provider instead."));

        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = false,
                ValidateAudience = false,
                IssuerSigningKey = signingKey,
                NameClaimType = "sub",
            };
        });
        builder.Services.AddAuthorization();
        builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.TypeInfoResolverChain.Insert(0, TasksJson.Default));

        // Attachments (task F1): verified content in a directory, or in an S3-compatible bucket when configured.
        var blobDirectory = builder.Configuration["Tasks:BlobDirectory"] ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data", "blobs");
        IBsyncBlobStore blobStore = builder.Configuration["Tasks:S3:ServiceUrl"] is { Length: > 0 } serviceUrl
            ? new S3BlobStore(
                new Amazon.S3.AmazonS3Client(
                    new Amazon.Runtime.BasicAWSCredentials(builder.Configuration["Tasks:S3:AccessKey"], builder.Configuration["Tasks:S3:SecretKey"]),
                    new Amazon.S3.AmazonS3Config { ServiceURL = serviceUrl, ForcePathStyle = true, AuthenticationRegion = builder.Configuration["Tasks:S3:Region"] ?? "us-east-1" }),
                builder.Configuration["Tasks:S3:Bucket"] ?? throw new InvalidOperationException("Set Tasks:S3:Bucket."),
                new BsyncFileSystemBlobStore(blobDirectory))
            {
                PresignHttp = serviceUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase),
                PresignUploads = true,
            }
            : new BsyncFileSystemBlobStore(blobDirectory);
        builder.Services.AddSingleton(blobStore);
        builder.Services.AddSingleton(new BlobJanitor(connectionString, blobStore, TimeProvider.System));

        var app = builder.Build();
        await TasksDb.EnsureTablesAsync(connectionString);
        var authority = await BsyncSqlServerSyncAuthority<TaskDocument>.CreateAsync(new BsyncSqlServerSyncAuthorityOptions<TaskDocument>
        {
            ConnectionString = connectionString,
            DocumentType = TasksJson.Default.TaskDocument,
            Collection = TasksJson.Collection,
            WriteHandler = new TaskWriteHandler(),
        });

        // Intents (task F3) live in their own collection; their handler changes tasks in the same transaction.
        var intents = await BsyncSqlServerSyncAuthority<TaskIntent>.CreateAsync(new BsyncSqlServerSyncAuthorityOptions<TaskIntent>
        {
            ConnectionString = connectionString,
            DocumentType = TasksJson.Default.TaskIntent,
            Collection = TasksJson.IntentCollection,
            WriteHandler = new IntentWriteHandler(authority),
        });

        app.UseBlazorFrameworkFiles();
        app.UseStaticFiles();
        app.UseAuthentication();
        app.UseAuthorization();

        // Development sign-in: a bearer token for any user and tenant (see developmentTokens above).
        if (developmentTokens)
        {
            var tokens = new JsonWebTokenHandler();
            app.MapPost("/api/token", (TokenRequest request) =>
                !BsyncIds.IsValid(request.User) || !BsyncIds.IsValid(request.Tenant)
                    ? Results.BadRequest()
                    : Results.Ok(new TokenResponse(tokens.CreateToken(new SecurityTokenDescriptor
                    {
                        Claims = new Dictionary<string, object> { ["sub"] = request.User, ["tenant"] = request.Tenant },
                        Expires = DateTime.UtcNow.AddHours(1),
                        SigningCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256),
                    }))));
        }

        // An ordinary API endpoint (a back office, an import, a job would look the same): it writes the application's
        // table with EF Core and publishes the replicated document in the same transaction (task B3).
        app.MapPost("/api/tasks", async (NewTask request, ClaimsPrincipal user, CancellationToken cancellationToken) =>
        {
            var tenant = user.FindFirst("tenant")?.Value;
            if (tenant is null || !BsyncIds.IsValid(request.Id))
            {
                return Results.BadRequest();
            }

            if (string.IsNullOrWhiteSpace(request.Title))
            {
                return Results.Problem(statusCode: 400, title: TaskRules.TitleRequired);
            }

            if (user.FindFirst("sub")?.Value is not { } actor) return Results.Unauthorized();
            try
            {
                var document = await new TaskApiPublication(connectionString, authority).CreateAsync(tenant, actor, request, cancellationToken);
                return Results.Created($"/api/tasks/{document.Id}", document);
            }
            catch (TaskCreationConflictException) { return Results.Conflict(); }
        }).RequireAuthorization();

        // Bundles (task F2): published by the server through an API endpoint, read by replicas.
        var bundles = await BsyncSqlServerSyncAuthority<BundleManifest>.CreateAsync(new BsyncSqlServerSyncAuthorityOptions<BundleManifest>
        {
            ConnectionString = connectionString,
            DocumentType = TasksJson.Default.BundleManifest,
            Collection = TasksJson.BundleCollection,
            WriteHandler = new ReadOnlyWriteHandler<BundleManifest>(),
        });
        BundleEndpoints.Map(app, connectionString, bundles);

        // Attachments (task F1): resumable uploads and range downloads next to the sync routes.
        var syncOptions = new BsyncEndpointOptions
        {
            SupportedSchemas = new HashSet<string>([TasksJson.SchemaId], StringComparer.Ordinal),
            ResolveScope = http => http.User.FindFirst("tenant")?.Value,
        };
        app.MapBitBsyncBlobs(blobStore, new TasksBlobAccess(connectionString), syncOptions).RequireAuthorization();

        app.MapBitBsyncCollections(
            syncOptions,
            collections => collections
                .Add(TasksJson.Collection, authority, BsyncJsonTypes<TaskDocument>.From(TasksJson.Default))
                .Add(TasksJson.IntentCollection, intents, BsyncJsonTypes<TaskIntent>.From(TasksJson.Default))
                .Add(TasksJson.BundleCollection, bundles, BsyncJsonTypes<BundleManifest>.From(TasksJson.Default)))
            .RequireAuthorization();

        app.MapFallbackToFile("index.html");
        app.Lifetime.ApplicationStopping.Register(() =>
        {
            bundles.DisposeAsync().AsTask().GetAwaiter().GetResult();
            intents.DisposeAsync().AsTask().GetAwaiter().GetResult();
            authority.DisposeAsync().AsTask().GetAwaiter().GetResult();
        });
        return app;
    }
}
