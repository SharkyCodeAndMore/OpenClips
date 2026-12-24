using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace OpenClips
{
    public class FirmaMala : Exception { public FirmaMala(string s) : base(s) { } }

    // Signature of the published files: only the owner of the private key can make an update, even if the GitHub account is stolen.
    // It is made by firmar.ps1, with RSA and SHA-256, and covers the program, the version, the file name and its content:
    // an old signed file can't be announced as a new version, nor one file as another.
    public static class Firma
    {
#if PRUEBA
        static readonly string Publica = Environment.GetEnvironmentVariable("OPENCLIPS_LLAVE") ?? Buena;
#else
        const string Publica = Buena;
#endif
        const string Buena = "<RSAKeyValue><Modulus>0cAwEzgFNeiOvMMXa+rZ+Wk7CDhIZO9G+oHSR2C6ice7gWRL7YBq+OwWJVfIVtq17mgW55/6Ct+yJ8iLNjRric93szaqbY/qKBvD8UJfVsVMRw/4x4eOw+wVTuPIno21IQvbrXXj8ico0Xm7N3T6+jfk4q+wckRvFRIA3uK9onigLbpwzV9B34ifJp8qScYuicFrAajvTNTOxPDnyJ4ot7br/+yIwG7hJUjDnu9uuJ8v/laayiStNJ4M0aDGrErFvgUrPeur/bdjosAm0piCylZvvOAe6rDzmOHSdqrRDDMHqr2EEfSJqQ6yLKvomANEqwAHrcXiHvbc9fEJ+uaofS0rt7Dd9KDUH9NUXoaGeOQHkU0N3ITCE9zUGrzr+szlBQH+mWm3pYQacZWlr9G0FpSG2sNgZPRJAxJzpfeRoPj1yGwrBFD5crJKI2QA1X3wrYHcq+GximgVk+kr2zRWaS88eOUyALJPXwWpLN5WbFxnU5cXPj+fN34B449Vvrnx</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";

        public static byte[] Texto(string version, string nombre, string sha) { return Encoding.UTF8.GetBytes("OpenClips\n" + version + "\n" + nombre + "\n" + sha.ToLowerInvariant()); }
        public static string Sha(string archivo) { using (var h = SHA256.Create()) using (var s = File.OpenRead(archivo)) return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant(); }

        public static bool Vale(string archivo, string nombre, string version, string firma)
        {
            try
            {
                using (var r = new RSACryptoServiceProvider())
                {
                    r.PersistKeyInCsp = false; r.FromXmlString(Publica);
                    return r.VerifyData(Texto(version, nombre, Sha(archivo)), CryptoConfig.MapNameToOID("SHA256"), Convert.FromBase64String((firma ?? "").Trim()));
                }
            }
            catch (FormatException) { return false; }
            catch (CryptographicException) { return false; }
        }
    }
}
