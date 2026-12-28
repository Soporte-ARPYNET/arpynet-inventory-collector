using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
namespace Arpynet.Portable;
// The public key is for the authorized TICKETZ inventory. No private key is embedded.
internal static class OemLicenseProtection {
    const string PublicKey = @"-----BEGIN PUBLIC KEY-----
MIIBojANBgkqhkiG9w0BAQEFAAOCAY8AMIIBigKCAYEA+TxqypUD71XV1jeih3hz
Z/xtBFAvSh5dkzMx67TZQWUZFqVSMBVR24xOIDJS6kYG5W8WolE2/qAvzPZ4Gnfy
MNny9FVAsXOaIxAoEWFnUxnxXqcc8N2m55gLhdtG9MaidjBobDeM05gS6FRia0jF
JiT8srD//leyQLO2BUxUNhiRWb0yrsnkCAJxgSrZz6Nhu8+3VLA/yEFHU/8XwfoS
DzFpRCp2mhbUEHCX2p9GRfhrALzZf50ku8FkXDUC9ENXbXSmvLjRde1L/YVZN5Q5
XSnoPASB30xb0dLCAc8aj67R4dQ5whg+eLnkdFaQ9tPjnc24D+RIuyg29xBGkqZi
N02UCkSyb4oXJAaxybif5Elf6XFDMxiYKnPBRZLb35NX8aMrxSXC6hbJBCtvI9wN
jtgSgbclv9vjNpklzmxpQlb3UBToNPBASax1ef0/YjYtyWWi0SYuKNKdD+UG/fmw
9vUILtZG0RJdqNQH/YkGPK6jPlXveCJJGTh2Yyd0mNc/AgMBAAE=
-----END PUBLIC KEY-----";
    internal static string? Seal(Guid captureId,string? value) {
        if(value==null)return null;
        if(!Regex.IsMatch(value,@"^[A-Z0-9]{5}(?:-[A-Z0-9]{5}){4}$",RegexOptions.IgnoreCase))return null;
        using var rsa=RSA.Create();rsa.ImportFromPem(PublicKey);
        byte[] plain=Encoding.ASCII.GetBytes(captureId.ToString("D")+"|"+value.ToUpperInvariant());
        try {return Convert.ToBase64String(rsa.Encrypt(plain,RSAEncryptionPadding.OaepSHA256));} finally {CryptographicOperations.ZeroMemory(plain);}
    }
}