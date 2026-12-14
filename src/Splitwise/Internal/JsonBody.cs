using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace Splitwise.Internal;

/// <summary>
/// Request bodies built as JSON objects, for endpoints whose keys are not fixed (such as the flattened
/// <c>users__{index}__{property}</c> keys) and that the generated classes therefore cannot describe.
/// </summary>
internal static class JsonBody
{
    public static HttpContent Create(JsonObject body) =>
        new StringContent(body.ToJsonString(), Encoding.UTF8, new MediaTypeHeaderValue("application/json"));
}
