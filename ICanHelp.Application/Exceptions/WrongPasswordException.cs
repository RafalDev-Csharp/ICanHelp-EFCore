using ICanHelp.Core.Exceptions;

namespace ICanHelp.Application.Exceptions;

/// <summary>
/// Zalogowany użytkownik podał złe hasło przy operacji, która wymaga jego potwierdzenia (usunięcie konta) – 400,
/// a nie 401: sesja jest ważna, więc frontend nie powinien jej odświeżać ani wylogowywać.
/// </summary>
public sealed class WrongPasswordException : CustomExceptions
{
    public WrongPasswordException() : base("The password is wrong.")
    {
    }
}
