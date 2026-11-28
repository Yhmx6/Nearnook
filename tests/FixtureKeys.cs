using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace WhaleChat.Tests
{
    // Built only into the test DLL. Handles synthetic tokens within a single test process.
    internal static class FixtureKeys
    {
        static readonly Dictionary<string,string> Secrets = new Dictionary<string,string>();
        public static byte[] Protect(byte[] value, byte[] origin, DataProtectionScope scope)
        {
            string text = Encoding.UTF8.GetString(value);
            if (text != "only-a-local-test-fixture" && text != "another-test-key" && text != "local-fixture-only")
                throw new InvalidOperationException("Only the synthetic test tokens are accepted.");
            byte[] handle = Guid.NewGuid().ToByteArray();
            Secrets.Add(Convert.ToBase64String(origin) + ":" + Convert.ToBase64String(handle),text);
            return handle;
        }
        public static byte[] Unprotect(byte[] handle, byte[] origin, DataProtectionScope scope)
        {
            string text;
            if (!Secrets.TryGetValue(Convert.ToBase64String(origin) + ":" + Convert.ToBase64String(handle),out text))
                throw new CryptographicException("Unknown fixture token.");
            return Encoding.UTF8.GetBytes(text);
        }
    }
}
