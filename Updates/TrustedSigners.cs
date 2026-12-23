using System.IO;
using System.Security.Cryptography;

namespace Your_Maid
{
    // Only a new, trusted build can change the accepted generations. Never take a
    // key, its role or the verification algorithm from the downloaded document.
    internal static class TrustedSigners
    {
        private static readonly string[] UpdateKeys = { "UpdatePublic.xml", "UpdatePublic.v2.xml" };
        internal const int SignatureLength = 384;

        internal static bool VerifyUpdate(byte[] envelope, byte[] signature) =>
            Verify(UpdateKeys, envelope, SignatureLength, signature);

#if !UPDATER
        private static readonly string[] CatalogKeys = { "LibraryPublic.xml", "LibraryPublic.v2.xml" };

        internal static bool VerifyCatalog(byte[] data, byte[] signature) =>
            Verify(CatalogKeys, data, 0, signature);
#endif

        private static bool Verify(string[] keys, byte[] data, int offset, byte[] signature)
        {
            if (data == null || data.Length <= offset || signature == null || signature.Length != SignatureLength)
                return false;
            foreach (var name in keys)
            {
                using (var stream = typeof(TrustedSigners).Assembly.GetManifestResourceStream(name))
                {
                    if (stream == null) continue;
                    using (var reader = new StreamReader(stream))
                    using (var rsa = new RSACryptoServiceProvider(new CspParameters(24) {
                        Flags = CspProviderFlags.CreateEphemeralKey }))
                    {
                        try
                        {
                            rsa.FromXmlString(reader.ReadToEnd());
                            if (rsa.PublicOnly && rsa.KeySize == SignatureLength * 8 &&
                                rsa.VerifyData(data, offset, data.Length - offset, signature,
                                    HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) return true;
                        }
                        catch (CryptographicException) { /* This key did not verify the signature. */ }
                    }
                }
            }
            return false;
        }
    }
}
