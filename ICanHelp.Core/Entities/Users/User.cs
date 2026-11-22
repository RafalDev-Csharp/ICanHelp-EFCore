using ICanHelp.Core.Enums;
using ICanHelp.Core.Exceptions;
using ICanHelp.Core.ValueObjects;

namespace ICanHelp.Core.Entities.Users;

public class User
{
    /// <summary>Name shown instead of a deleted account (in offers, conversations, ratings).</summary>
    public const string DeletedFullName = "Konto usunięte";

    public UserId Id { get; private set; }

    public UserName UserName { get; private set; }
    public FullName FullName { get; private set; }

    /// <summary>Hash of the password. The plain password is never stored.</summary>
    public string PasswordHash { get; private set; }

    public UserRole Role { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public bool IsLocked { get; private set; }

    public Description? Description { get; private set; }
    public ContactData ContactData { get; private set; }

    /// <summary>When the user accepted the terms and the privacy policy (sign-up). Null – accounts from before.</summary>
    public DateTime? TermsAcceptedAt { get; private set; }

    /// <summary>When the user deleted the account (personal data removed). Null – an active account.</summary>
    public DateTime? DeletedAt { get; private set; }

    public bool IsDeleted => DeletedAt is not null;

    // Required by EF Core.
    private User()
    {
    }

    public User(UserId id, UserName userName, FullName fullName, string passwordHash,
        ContactData contactData, DateTime createdAtUtc, UserRole role = UserRole.User)
    {
        EnsurePasswordHash(passwordHash);
        ArgumentNullException.ThrowIfNull(contactData);

        Id = id;
        UserName = userName;
        FullName = fullName;
        PasswordHash = passwordHash;
        ContactData = contactData;
        CreatedAt = createdAtUtc;
        Role = role;
        IsLocked = false;
    }

    public void UpdateProfile(FullName fullName, Description? description, ContactData contactData)
    {
        ArgumentNullException.ThrowIfNull(contactData);

        FullName = fullName;
        Description = description;
        ContactData = contactData;
    }

    public void ChangePasswordHash(string passwordHash)
    {
        EnsurePasswordHash(passwordHash);
        PasswordHash = passwordHash;
    }

    public void ChangeRole(UserRole role)
    {
        if (!Enum.IsDefined(role))
        {
            throw new DomainRuleException($"Role: {role} is invalid.");
        }

        Role = role;
    }

    public void Lock() => IsLocked = true;

    public void Unlock() => IsLocked = false;

    /// <summary>Consent to the terms and the privacy policy – required at sign-up, the time is kept as proof.</summary>
    public void AcceptTerms(DateTime acceptedAtUtc) => TermsAcceptedAt = acceptedAtUtc;

    /// <summary>
    /// The user deletes the account (GDPR „right to erasure”). The row stays – offers, messages and ratings of other
    /// people point to it – but every personal detail is replaced: name „Konto usunięte”, unique placeholders for
    /// the user name and e-mail (both have unique indexes), no description, no password (signing in is impossible),
    /// locked (a token that is still valid cannot create anything). Cannot be undone.
    /// </summary>
    public void Delete(DateTime deletedAtUtc)
    {
        if (IsDeleted)
        {
            throw new DomainRuleException("The account is already deleted.");
        }

        var placeholder = $"usuniete-{Id.Value:N}";
        UserName = placeholder[..30];
        FullName = DeletedFullName;
        Description = null;
        ContactData = new ContactData(new Email($"{placeholder}@usuniete.invalid"), new PhoneNumber("100000000"),
            "-", "-", "-");
        PasswordHash = DeletedPasswordHash;
        IsLocked = true;
        DeletedAt = deletedAtUtc;
    }

    // Not a valid hash of any password – nobody can sign in to a deleted account.
    private const string DeletedPasswordHash = "deleted";

    private static void EnsurePasswordHash(string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
        {
            throw new InvalidPasswordException();
        }
    }
}
