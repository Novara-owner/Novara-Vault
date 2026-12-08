using Novara.Models;
using Novara.Sync.Server;
using Novara.Sync.Server.Storage;
using Microsoft.Extensions.Logging;

namespace Novara.Server;


public static class SyncEndpoints
{


    private const string SpaceHeader = SyncApi.SpaceHeader;
    private const string DeviceHeader = SyncApi.DeviceHeader;
    private const string KeyWrapVersionHeader = SyncApi.KeyWrapVersionHeader;
    private const string VersionHeader = SyncApi.VersionHeader;

    private const string ReadPrefix = SyncApi.ReadScheme + " ";


    private const string ContainerV5Header = SyncApi.ContainerV5Header;
    private const string ChunkIdsHeader = SyncApi.ChunkIdsHeader;

    public static void MapSyncEndpoints(this WebApplication app)
    {
        var api = app.MapGroup(SyncApi.ApiPrefix);







        api.AddEndpointFilter(async (context, next) =>
        {
            try
            {
                return await next(context);
            }
            catch (SpaceGoneException)
            {
                return Error(SyncErrorCode.SpaceNotFound, "space not found");
            }
            catch (SpaceStoreException e)
            {




                (context.HttpContext.RequestServices.GetService(typeof(ILoggerFactory)) as ILoggerFactory)
                    ?.CreateLogger("SyncEndpoints").LogError(e, "sync storage failure");
                return Error(SyncErrorCode.ServerError, e.Message);
            }



            catch (BadHttpRequestException e)
            {
                if (e.StatusCode == StatusCodes.Status413PayloadTooLarge)
                    return Error(SyncErrorCode.PayloadTooLarge, "request body exceeds the endpoint limit",
                        BodyLimitFor(context.HttpContext));
                return Error(SyncErrorCode.BadRequest, e.Message);
            }




            catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
            {
                (context.HttpContext.RequestServices.GetService(typeof(ILoggerFactory)) as ILoggerFactory)
                    ?.CreateLogger("SyncEndpoints").LogError(e, "sync storage failure (raw IO)");
                return Error(SyncErrorCode.ServerError, e.Message);
            }
        });

        api.MapPost("/devices/register", (DeviceRegistrationRequest body, SpaceService service, HttpContext ctx) =>
        {
            if (!FileSpaceStore.IsSafeId(body.SpaceId))
                return Error(SyncErrorCode.BadRequest, "space id is not valid");


            if ((body.DeviceName?.Length ?? 0) > 128)
                return Error(SyncErrorCode.BadRequest, "device name is too long");



            var result = service.RegisterDevice(body.SpaceId, body.EnrollmentSecret, body.DeviceName ?? "",
                ctx.Connection.RemoteIpAddress?.ToString());
            if (!result.Success) return Map(result);

            return Results.Ok(new DeviceRegistrationResponse
            {
                DeviceId = result.Value!.DeviceId,
                DeviceToken = result.Value.DeviceToken,
            });
        }).AddEndpointFilter(async (context, next) =>
        {




            const long MaxRegistrationBytes = 16 * 1024;
            var http = context.HttpContext;
            if (http.Request.ContentLength is > MaxRegistrationBytes)
                return Error(SyncErrorCode.PayloadTooLarge, $"registration body exceeds {MaxRegistrationBytes} bytes", MaxRegistrationBytes);
            var sizeFeature = http.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
            if (sizeFeature is { IsReadOnly: false }) sizeFeature.MaxRequestBodySize = MaxRegistrationBytes;
            return await next(context);
        });

        api.MapGet("/space/info", (HttpContext ctx, SpaceService service) =>
        {


            var auth = ResolveDevice(ctx, service);
            return auth.Success ? Results.Ok(service.GetInfo(auth.Value!.Space).Value) : Map(auth);
        });

        api.MapGet("/space/data", (HttpContext ctx, SpaceService service, long? version) =>
        {
            var auth = AuthorizeRead(ctx, service);
            if (!auth.Success) return Map(auth);


            var containerV5 = ctx.Request.Headers[ContainerV5Header].ToString() == "1";
            var deviceAuth = !ctx.Request.Headers.Authorization.ToString().StartsWith(ReadPrefix, StringComparison.OrdinalIgnoreCase);
            var result = service.GetData(auth.Value!, version ?? 0, containerV5Capable: containerV5, deviceAuth: deviceAuth);
            if (!result.Success) return Map(result);

            ctx.Response.Headers[VersionHeader] = result.Value!.Version.Version
                .ToString(System.Globalization.CultureInfo.InvariantCulture);


            return Results.Content(result.Value.Json, "application/json");
        });




        api.MapPut("/space/data", async (HttpContext ctx, SpaceService service, string? force) =>
        {


            var auth = ResolveDevice(ctx, service);
            if (!auth.Success) return Map(auth);

            if (!TryReadIfMatch(ctx, out var baseVersion))
                return Error(SyncErrorCode.BadRequest, "If-Match header with the base version is required");



            var containerV5 = string.Equals(ctx.Request.Headers[ContainerV5Header].ToString(), "1", StringComparison.Ordinal);
            if (auth.Value!.Space.ContainerGeneration == 5 && !containerV5)
                return Error(SyncErrorCode.UpgradeRequired,
                    "this space has been upgraded to the v5 container format — update this client");





            if (ctx.Request.ContentLength is long declaredLength && declaredLength > service.Options.MaxPayloadBytes)
                return Error(SyncErrorCode.PayloadTooLarge, "payload exceeds the server limit",
                    service.Options.MaxPayloadBytes);

            using var reader = new StreamReader(ctx.Request.Body, System.Text.Encoding.UTF8);
            var body = await reader.ReadToEndAsync();
            if (string.IsNullOrWhiteSpace(body)) return Error(SyncErrorCode.BadRequest, "envelope body is required");



            var chunkIds = ctx.Request.Headers[ChunkIdsHeader].ToString()
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
            var result = service.PutData(auth.Value!.Space, auth.Value.Device, body, baseVersion, WantsForce(force),
                containerV5Capable: containerV5, chunkIds: chunkIds);
            return result.Success ? Results.Ok(new { version = result.Value }) : Map(result);
        });



        api.MapPut("/space/chunks/{chunkId}", async (HttpContext ctx, SpaceService service, string chunkId) =>
        {
            var auth = ResolveDevice(ctx, service);
            if (!auth.Success) return Map(auth);





            var quota = auth.Value!.Space.QuotaBytes > 0 ? auth.Value.Space.QuotaBytes : service.Options.DefaultQuotaBytes;
            var chunkCeiling = quota > 0 ? quota + 64 * 1024 : service.Options.MaxPayloadBytes + 64 * 1024;

            chunkCeiling = Math.Min(chunkCeiling, SpaceService.MaxChunkBytes);
            var sizeFeature = ctx.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
            if (sizeFeature is { IsReadOnly: false }) sizeFeature.MaxRequestBodySize = chunkCeiling;
            if (quota > 0 && ctx.Request.ContentLength is long declared && declared > quota)
                return Error(SyncErrorCode.QuotaExceeded, "chunk exceeds the space quota", quota, service.GetChunkBytes(auth.Value!.Space.SpaceId));





            if (ctx.Request.ContentLength is long chunkDeclared && chunkDeclared > SpaceService.MaxChunkBytes)
                return Error(SyncErrorCode.PayloadTooLarge,
                    "chunk is larger than the per-chunk limit of " +
                    (SpaceService.MaxChunkBytes / (1024 * 1024)).ToString(System.Globalization.CultureInfo.InvariantCulture) + " MiB",
                    SpaceService.MaxChunkBytes);





            byte[] body;
            using (var ms = new System.IO.MemoryStream())
            {
                await ctx.Request.Body.CopyToAsync(ms, ctx.RequestAborted);
                body = ms.GetBuffer();
                Array.Resize(ref body, (int)ms.Length);
            }
            if (body.Length == 0) return Error(SyncErrorCode.BadRequest, "chunk body is required");

            var result = service.PutChunk(auth.Value!.Space, chunkId.ToLowerInvariant(), body);
            return result.Success ? Results.Ok(new { id = chunkId.ToLowerInvariant() }) : Map(result);
        });

        api.MapGet("/space/chunks/{chunkId}", (HttpContext ctx, SpaceService service, string chunkId) =>
        {
            var auth = AuthorizeRead(ctx, service);
            if (!auth.Success) return Map(auth);


            var containerV5 = ctx.Request.Headers[ContainerV5Header].ToString() == "1";
            var deviceAuth = !ctx.Request.Headers.Authorization.ToString().StartsWith(ReadPrefix, StringComparison.OrdinalIgnoreCase);


            var result = service.GetChunkPath(auth.Value!, chunkId.ToLowerInvariant(), containerV5Capable: containerV5, deviceAuth: deviceAuth);
            if (!result.Success) return Map(result);
            try
            {




                var stream = new FileStream(result.Value!, FileMode.Open, FileAccess.Read,
                    FileShare.Read | FileShare.Delete);
                return Results.Stream(stream, "application/octet-stream");
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                return Error(SyncErrorCode.NotFound, "chunk not found");
            }
        });


        api.MapGet("/capabilities", (SpaceService service) => Results.Ok(service.Capabilities()));

        api.MapGet("/space/versions", (HttpContext ctx, SpaceService service) =>
        {
            var auth = AuthorizeDevice(ctx, service);
            return auth.Success ? Results.Ok(service.ListVersions(auth.Value!.Space).Value) : Map(auth);
        });

        api.MapGet("/space/keywrap", (HttpContext ctx, SpaceService service) =>
        {
            var auth = AuthorizeRead(ctx, service);
            if (!auth.Success) return Map(auth);

            var result = service.GetKeyWrap(auth.Value!);
            if (!result.Success) return Map(result);

            ctx.Response.Headers[KeyWrapVersionHeader] = auth.Value!.KeyWrapVersion
                .ToString(System.Globalization.CultureInfo.InvariantCulture);
            return Results.Content(result.Value!, "application/json");
        });

        api.MapPut("/space/keywrap", async (HttpContext ctx, SpaceService service) =>
        {
            var auth = AuthorizeDevice(ctx, service);
            if (!auth.Success) return Map(auth);

            if (!TryReadIfMatch(ctx, out var ifMatch))
                return Error(SyncErrorCode.BadRequest, "If-Match header with the keywrap version is required");





            if (ctx.Request.ContentLength is long declaredKeyWrapLength
                && declaredKeyWrapLength > SyncServerOptions.KeyWrapMaxBytes)
                return Error(SyncErrorCode.PayloadTooLarge, "keywrap record exceeds the server limit");
            var kwSizeFeature = ctx.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
            if (kwSizeFeature is { IsReadOnly: false }) kwSizeFeature.MaxRequestBodySize = SyncServerOptions.KeyWrapMaxBytes;

            using var reader = new StreamReader(ctx.Request.Body, System.Text.Encoding.UTF8);
            var body = await reader.ReadToEndAsync();
            if (string.IsNullOrWhiteSpace(body)) return Error(SyncErrorCode.BadRequest, "keywrap body is required");

            var result = service.PutKeyWrap(auth.Value!.Space, body, ifMatch);
            return result.Success ? Results.Ok(new { keyWrapVersion = result.Value }) : Map(result);
        });


        api.MapPost("/space/read-token", (HttpContext ctx, SpaceService service) =>
        {
            var auth = AuthorizeDevice(ctx, service);
            if (!auth.Success) return Map(auth);

            var result = service.IssueReadToken(auth.Value!.Space);
            return result.Success
                ? Results.Ok(new ReadTokenResponse { ReadToken = result.Value! })
                : Map(result);
        });

        api.MapDelete("/space/read-token", (HttpContext ctx, SpaceService service) =>
        {
            var auth = AuthorizeDevice(ctx, service);
            if (!auth.Success) return Map(auth);

            var result = service.RevokeReadToken(auth.Value!.Space);
            return result.Success ? Results.NoContent() : Map(result);
        });





        api.MapPost("/space/editor-device", (HttpContext ctx, SpaceService service) =>
        {
            var auth = AuthorizeDevice(ctx, service);
            if (!auth.Success) return Map(auth);

            var result = service.IssueEditorDevice(auth.Value!.Space);
            if (!result.Success) return Map(result);

            return Results.Ok(new DeviceRegistrationResponse
            {
                DeviceId = result.Value!.DeviceId,
                DeviceToken = result.Value.DeviceToken,
            });
        });

        api.MapGet("/devices", (HttpContext ctx, SpaceService service) =>
        {
            var auth = AuthorizeDevice(ctx, service);
            return auth.Success ? Results.Ok(service.ListDevices(auth.Value!.Space.SpaceId).Value) : Map(auth);
        });

        api.MapDelete("/devices/{deviceId}", (string deviceId, HttpContext ctx, SpaceService service) =>
        {
            var auth = AuthorizeDevice(ctx, service);
            if (!auth.Success) return Map(auth);

            var result = service.RevokeDevice(auth.Value!.Space.SpaceId, deviceId);
            return result.Success ? Results.NoContent() : Map(result);
        });

        api.MapPost("/devices/{deviceId}/reset-token", (string deviceId, HttpContext ctx, SpaceService service) =>
        {
            var auth = AuthorizeDevice(ctx, service);
            if (!auth.Success) return Map(auth);

            var result = service.ResetToken(auth.Value!.Space.SpaceId, deviceId);
            if (!result.Success) return Map(result);

            return Results.Ok(new DeviceRegistrationResponse
            {
                DeviceId = result.Value!.DeviceId,
                DeviceToken = result.Value.DeviceToken,
            });
        });
    }






    private sealed record DeviceContext(SpaceRecord Space, DeviceRecord Device);



    private const string AuthSnapshotKey = "novara.auth.snapshot";






    private static SyncResult<DeviceContext> ResolveDevice(HttpContext ctx, SpaceService service)
    {


        if (ctx.Items.TryGetValue(AuthSnapshotKey, out var cached) && cached is SyncResult<DeviceContext> hit)
            return hit;




        if (ctx.Request.Headers.Authorization.ToString()
                .StartsWith(ReadPrefix, StringComparison.OrdinalIgnoreCase))
            return SyncResult<DeviceContext>.Fail(SyncErrorCode.Forbidden, "this credential is read-only");

        var spaceId = ctx.Request.Headers[SpaceHeader].ToString();
        var deviceId = ctx.Request.Headers[DeviceHeader].ToString();
        if (!FileSpaceStore.IsSafeId(spaceId))
            return SyncResult<DeviceContext>.Fail(SyncErrorCode.BadRequest, "space header is missing or invalid");
        if (string.IsNullOrEmpty(deviceId))
            return SyncResult<DeviceContext>.Fail(SyncErrorCode.BadRequest, "device header is required");



        var auth = service.Authenticate(spaceId, deviceId, ReadBearer(ctx));
        if (!auth.Success) return SyncResult<DeviceContext>.Fail(auth.Error, auth.Message, auth.CurrentVersion);

        var result = SyncResult<DeviceContext>.Ok(new DeviceContext(auth.Value!.Space, auth.Value.Device));
        ctx.Items[AuthSnapshotKey] = result;
        return result;
    }






    private static SyncResult<DeviceContext> AuthorizeDevice(HttpContext ctx, SpaceService service)
    {
        var resolved = ResolveDevice(ctx, service);
        if (!resolved.Success) return resolved;
        return resolved.Value!.Device.Kind == DeviceKind.Editor
            ? SyncResult<DeviceContext>.Fail(SyncErrorCode.Forbidden, "this credential is data-only")
            : resolved;
    }






    private static SyncResult<SpaceRecord> AuthorizeRead(HttpContext ctx, SpaceService service)
    {
        var spaceId = ctx.Request.Headers[SpaceHeader].ToString();
        if (!FileSpaceStore.IsSafeId(spaceId))
            return SyncResult<SpaceRecord>.Fail(SyncErrorCode.BadRequest, "space header is missing or invalid");

        var header = ctx.Request.Headers.Authorization.ToString();
        if (!header.StartsWith(ReadPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var device = ResolveDevice(ctx, service);
            return device.Success
                ? SyncResult<SpaceRecord>.Ok(device.Value!.Space)
                : SyncResult<SpaceRecord>.Fail(device.Error, device.Message, device.CurrentVersion);
        }



        return service.AuthorizeRead(spaceId, header[ReadPrefix.Length..].Trim(),
            ctx.Connection.RemoteIpAddress?.ToString());
    }

    private static string? ReadBearer(HttpContext ctx)
    {
        var header = ctx.Request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        return header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? header[prefix.Length..].Trim() : null;
    }

    private static bool TryReadIfMatch(HttpContext ctx, out long version)
    {
        version = 0;
        var raw = ctx.Request.Headers.IfMatch.ToString().Trim().Trim('"');
        return !string.IsNullOrEmpty(raw) && long.TryParse(raw, out version) && version >= 0;
    }





    private static bool WantsForce(string? raw)
        => !string.IsNullOrEmpty(raw) && raw != "0" && !raw.Equals("false", StringComparison.OrdinalIgnoreCase);

    private static IResult Map<T>(SyncResult<T> result)
        => Results.Json(
            new SyncErrorResponse
            {
                Error = Code(result.Error),
                Message = result.Message,
                CurrentVersion = result.CurrentVersion,


                LimitBytes = result.LimitBytes,
                UsedBytes = result.UsedBytes,
            },
            statusCode: Status(result.Error));

    private static IResult Error(SyncErrorCode code, string message)
        => Results.Json(new SyncErrorResponse { Error = Code(code), Message = message }, statusCode: Status(code));


    private static IResult Error(SyncErrorCode code, string message, long limitBytes)
        => Results.Json(
            new SyncErrorResponse { Error = Code(code), Message = message, LimitBytes = limitBytes },
            statusCode: Status(code));


    private static IResult Error(SyncErrorCode code, string message, long limitBytes, long usedBytes)
        => Results.Json(
            new SyncErrorResponse { Error = Code(code), Message = message, LimitBytes = limitBytes, UsedBytes = usedBytes },
            statusCode: Status(code));




    private static long BodyLimitFor(HttpContext http)
    {
        var path = (http.Request.Path.Value ?? string.Empty).ToLowerInvariant();
        if (path.Contains("/space/chunks", StringComparison.Ordinal)) return SpaceService.MaxChunkBytes;
        if (path.EndsWith("/space/keywrap", StringComparison.Ordinal)) return SyncServerOptions.KeyWrapMaxBytes;
        if (path.EndsWith("/devices/register", StringComparison.Ordinal)) return 16L * 1024;
        var service = http.RequestServices.GetService(typeof(SpaceService)) as SpaceService;
        return service?.Options.MaxPayloadBytes ?? 64L * 1024 * 1024;
    }


    private static int Status(SyncErrorCode code) => SyncErrorCodes.HttpStatus(code);

    private static string Code(SyncErrorCode code) => SyncErrorCodes.ToWire(code);
}
