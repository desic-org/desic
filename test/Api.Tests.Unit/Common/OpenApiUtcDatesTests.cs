using AwesomeAssertions;
using Desic.Api.Common;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using System.Text.Json;

namespace Desic.Api.Tests.Unit.Common;

public class OpenApiUtcDatesTests
{
    public static TheoryData<string?, string?> Sources => new()
    {
        { null, OpenApiUtcDates.Description }, // a response
        { BindingSource.Body.Id, OpenApiUtcDates.Description },
        { BindingSource.Query.Id, null }, // can have any offset
        { BindingSource.Path.Id, null },
    };

    [Theory, MemberData(nameof(Sources))]
    public async Task TransformAsync_DateWithTime_InUtcExceptInAnAddress(string? source, string? expected)
        => (await Transform("date-time", source)).Should().Be(expected);

    [Fact]
    public async Task TransformAsync_DateWithoutTime_NoDescription()
        => (await Transform("date", source: null)).Should().BeNull();

    private static async Task<string?> Transform(string format, string? source)
    {
        var schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = format };
        var context = new OpenApiSchemaTransformerContext
        {
            ApplicationServices = new ServiceCollection().BuildServiceProvider(),
            DocumentName = "v1",
            JsonPropertyInfo = null,
            JsonTypeInfo = JsonSerializerOptions.Default.GetTypeInfo(typeof(DateTime)),
            ParameterDescription = source is null ? null : new ApiParameterDescription { Source = new BindingSource(source, source, isGreedy: false, isFromRequest: true) },
        };

        await new OpenApiUtcDates().TransformAsync(schema, context, TestContext.Current.CancellationToken);

        return schema.Description;
    }
}
