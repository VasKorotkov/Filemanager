using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace FileManagerService.Utils
{
    public class SHA1
    {
        public static string GetHash(string input, DateTime? timestamp = null)
        {
            timestamp = timestamp ?? DateTime.UtcNow;
            using (var sha1 = new SHA1Managed())
            {
                input = $"{input}{timestamp.Value}{timestamp.Value.Millisecond}";
                var hash = sha1.ComputeHash(Encoding.UTF8.GetBytes(input));
                return hash.Aggregate(new StringBuilder(hash.Length * 2), (a, b) => a.Append(b.ToString("X2"))).ToString();
            }
        }

    }
}
