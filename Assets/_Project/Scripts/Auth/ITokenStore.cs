
namespace Slingtone
{
    /// <summary>Where the device's login (JWT) token is persisted between runs.</summary>
    public interface ITokenStore
    {
        /// <summary>True when the backing store protects the token from other users / casual file browsing.</summary>
        bool IsSecure { get; }

        /// <summary>Human readable description for logs, e.g. "Windows Credential Manager".</summary>
        string Description { get; }

        bool TryLoad(out string token);

        /// <summary>Persists the token, replacing any previous one. Throws if the token could not be stored.</summary>
        void Save(string token);

        void Delete();
    }
}
