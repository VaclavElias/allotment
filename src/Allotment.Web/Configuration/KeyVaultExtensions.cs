using Azure.Core;
using Azure.Identity;

namespace Allotment.Web.Configuration;

/// <summary>
/// Loads secrets from Azure Key Vault into configuration.
/// </summary>
public static class KeyVaultExtensions
{
    /// <summary>
    /// Adds the vault at <c>KeyVault:VaultUri</c> when <c>KeyVault:Enabled</c> is true. A secret named
    /// <c>Authentication--Google--ClientSecret</c> is read as <c>Authentication:Google:ClientSecret</c>.
    /// </summary>
    public static void AddKeyVault(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (!builder.Configuration.GetValue<bool>("KeyVault:Enabled")) return;

        var vaultUri = builder.Configuration["KeyVault:VaultUri"];

        if (!Uri.TryCreate(vaultUri, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException("KeyVault:VaultUri must be an absolute HTTPS URI when KeyVault:Enabled is true. Set it, or set KeyVault:Enabled to false to run without the vault.");
        }

        // Locally the vault is read as the account signed in to Visual Studio; when hosted, as the app's own identity.
        TokenCredential credential = builder.Environment.IsDevelopment()
            ? new VisualStudioCredential()
            : new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned);

        builder.Configuration.AddAzureKeyVault(uri, credential);
    }
}