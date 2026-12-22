using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Your_Maid.Updates
{
    internal static class SignedRelease
    {
        // Only the maintainer's integration probe invokes this private method with test=true.
        private static byte[] Verify(byte[] envelope, bool test)
        {
            const int signatureLength = 384;
            var prefix = Encoding.ASCII.GetBytes(test ? "Your-Maid/test/v1\n" : "Your-Maid/stable/v1\n");
            int offset = signatureLength + prefix.Length;
            if (envelope == null || envelope.Length <= offset || envelope.Length > offset + 65536)
                return null;
            for (int i = 0; i < prefix.Length; i++)
                if (envelope[signatureLength + i] != prefix[i]) return null;

            var signature = new byte[signatureLength];
            Buffer.BlockCopy(envelope, 0, signature, 0, signatureLength);
            try
            {
                using (var key = typeof(SignedRelease).Assembly.GetManifestResourceStream("UpdatePublic.xml"))
                using (var rsa = new RSACryptoServiceProvider(new CspParameters(24) {
                    Flags = CspProviderFlags.CreateEphemeralKey }))
                {
                    if (key == null) return null;
                    using (var reader = new StreamReader(key)) rsa.FromXmlString(reader.ReadToEnd());
                    if (!rsa.VerifyData(envelope, signatureLength, envelope.Length - signatureLength,
                        signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) return null;
                }
            }
            catch (CryptographicException) { return null; }
            var json = new byte[envelope.Length - offset];
            Buffer.BlockCopy(envelope, offset, json, 0, json.Length);
            return json;
        }

        internal static UpdatePlan Preview(byte[] envelope, byte[] installed, byte[] target,
            Version updater, DateTimeOffset now)
        {
            var index = Verify(envelope, false);
            return index == null ? new UpdatePlan(UpdateStatus.Untrusted) :
                UpdateManager.Preview(index, installed, target, updater, now);
        }
    }
}
