using System.Net;

namespace Splitwise.Internal.Mapping;

internal static class MappingErrors
{
    /// <summary>A successful response lacks a value the client cannot do without, such as an ID.</summary>
    public static SplitwiseApiException Missing(string objectName, string field) =>
        new($"The Splitwise response contains a {objectName} without '{field}'.", HttpStatusCode.OK);

    /// <summary>A successful response contains a value the client cannot read, such as an amount that is not a number.</summary>
    public static SplitwiseApiException Invalid(string objectName, string field, string value) =>
        new($"The Splitwise response contains a {objectName} with an invalid '{field}': '{value}'.", HttpStatusCode.OK);
}
