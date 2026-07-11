using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

using GitCredentialManager;

using Launcher.Models;

using NLog;

namespace Launcher.Helpers;

public static class CredentialHelper
{
    private const string CredStoreEnv = "GCM_CREDENTIAL_STORE";

    private const string PasswordService = "passwords";

    private const string PasswordFile = ".password";

    private static readonly Logger _logger = LogManager.GetCurrentClassLogger();
    private static readonly ICredentialStore? _store = CreateStore();

    private static ICredentialStore? CreateStore()
    {
        if (OperatingSystem.IsWindows())
            return null;

        try
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(CredStoreEnv)))
            {
                string? store = RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "keychain"
                    : RuntimeInformation.IsOSPlatform(OSPlatform.Linux) ? "secretservice"
                    : null;

                if (store is not null)
                    Environment.SetEnvironmentVariable(CredStoreEnv, store);
            }

            return CredentialManager.Create("OSFRLauncher");
        }
        catch (Exception ex)
        {
            _logger.Warn(ex, "Credential store unavailable.");
            return null;
        }
    }

    public static string? GetPassword(ServerInfo server)
    {
        if (OperatingSystem.IsWindows())
        {
            var path = Path.Combine(server.SavePath, PasswordFile);

            if (!File.Exists(path))
                return null;

            try
            {
                return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser));
            }
            catch
            {
                return null;
            }
        }

        if (_store is null)
            return null;

        try
        {
            return _store.Get(PasswordService, server.SavePath)?.Password;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to read the password from the OS credential store.");

            return null;
        }
    }

    public static void SavePassword(ServerInfo server, string password)
    {
        if (OperatingSystem.IsWindows())
        {
            File.WriteAllBytes(Path.Combine(server.SavePath, PasswordFile), ProtectedData.Protect(Encoding.UTF8.GetBytes(password), null, DataProtectionScope.CurrentUser));
            return;
        }

        if (_store is null)
            return;

        try
        {
            _store.AddOrUpdate(PasswordService, server.SavePath, password);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to write the password to the OS credential store.");
        }
    }

    public static void Clear(ServerInfo server)
    {
        if (OperatingSystem.IsWindows())
        {
            var path = Path.Combine(server.SavePath, PasswordFile);

            if (File.Exists(path))
                File.Delete(path);

            return;
        }

        if (_store is null)
            return;

        try
        {
            _store.Remove(PasswordService, server.SavePath);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to remove the password from the OS credential store.");
        }
    }
}
