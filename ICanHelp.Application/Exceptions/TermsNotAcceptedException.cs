using ICanHelp.Core.Exceptions;

namespace ICanHelp.Application.Exceptions;

/// <summary>Rejestracja bez zgody na regulamin i politykę prywatności (400).</summary>
public sealed class TermsNotAcceptedException : CustomExceptions
{
    public TermsNotAcceptedException() : base("The terms and the privacy policy must be accepted.")
    {
    }
}
