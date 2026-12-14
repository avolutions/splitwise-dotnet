using Microsoft.Extensions.Options;

namespace Splitwise.Extensions.DependencyInjection;

/// <summary>
/// Runs <see cref="SplitwiseClientOptions.Validate"/> for the options system, so invalid settings fail at startup.
/// </summary>
internal sealed class SplitwiseClientOptionsValidator : IValidateOptions<SplitwiseClientOptions>
{
    public ValidateOptionsResult Validate(string? name, SplitwiseClientOptions options)
    {
        try
        {
            options.Validate();
            return ValidateOptionsResult.Success;
        }
        catch (ArgumentException exception)
        {
            return ValidateOptionsResult.Fail($"Invalid Splitwise client options: {exception.Message}");
        }
    }
}
