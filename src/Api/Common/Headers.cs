namespace Desic.Api.Common;

public static class Headers
{
    public static void AddResponseHeaderEntityId(this HttpContext httpContext, Guid entityId)
    {
        httpContext.Response.Headers.Append(Keys.EntityId, entityId.ToString());
    }

    // for actions with the ReturnsETag attribute; clients send it back in the If-Match header (see ApiControllerBase.TryReadIfMatch)
    public static void AddResponseHeaderETag(this HttpContext httpContext, Guid version)
    {
        httpContext.Response.Headers.ETag = $"\"{version}\"";
    }

    public static class Keys
    {
        public const string EntityId = "Entity-Id";
        public const string ETag = nameof(ETag);
        public const string IfMatch = "If-Match";
        public const string Prefer = nameof(Prefer);
        public const string SystemMode = "System-Mode"; // see SystemModeMiddleware
    }

    public static class Values
    {
        public const string PreferRepresentation = "return=representation";

        public static bool IsPreferRepresentation(string? preferHeaderValue)
        {
            return PreferRepresentation.Equals(preferHeaderValue, StringComparison.OrdinalIgnoreCase);
        }
    }
}
