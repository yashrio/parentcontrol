using System.Security.Cryptography;
using System.Text;

namespace ParentControl.Shared.Cryptography;

/// <summary>
/// 消息加密器 - 使用 AES-256-CBC 加密
/// </summary>
public static class MessageEncryptor
{
    private const int KeySize = 256; // AES-256
    private const int IvSize = 128; // IV 大小

    /// <summary>
    /// 生成随机密钥
    /// </summary>
    public static string GenerateKey()
    {
        using var aes = Aes.Create();
        aes.KeySize = KeySize;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        aes.GenerateKey();
        return Convert.ToBase64String(aes.Key);
    }

    /// <summary>
    /// 生成随机 IV
    /// </summary>
    public static string GenerateIv()
    {
        var iv = new byte[IvSize];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(iv);
        return Convert.ToBase64String(iv);
    }

    /// <summary>
    /// 加密消息
    /// </summary>
    /// <param name="message">明文消息</param>
    /// <param name="key">密钥（Base64 编码）</param>
    /// <returns>加密后的 Base64 编码</returns>
    public static string Encrypt(string message, string key)
    {
        if (string.IsNullOrEmpty(message))
        {
            return string.Empty;
        }

        var keyBytes = Convert.FromBase64String(key);
        var messageBytes = Encoding.UTF8.GetBytes(message);

        using var aes = Aes.Create();
        aes.Key = keyBytes;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        aes.GenerateIV();
        using var encryptor = aes.CreateEncryptor();
        using var msEncrypt = new MemoryStream();
        using (var csEncrypt = new CryptoStream(msEncrypt, encryptor, CryptoStreamMode.Write))
        {
            using (var swEncrypt = new StreamWriter(csEncrypt))
            {
                swEncrypt.Write(message);
            }
        }

        var encrypted = msEncrypt.ToArray();
        var result = CombineByteArray(aes.IV, encrypted);
        return Convert.ToBase64String(result);
    }

    /// <summary>
    /// 解密消息
    /// </summary>
    /// <param name="encrypted">加密后的 Base64 编码</param>
    /// <param name="key">密钥（Base64 编码）</param>
    /// <returns>解密后的明文</returns>
    public static string Decrypt(string encrypted, string key)
    {
        if (string.IsNullOrEmpty(encrypted))
        {
            return string.Empty;
        }

        var keyBytes = Convert.FromBase64String(key);
        var fullBytes = Convert.FromBase64String(encrypted);

        using var aes = Aes.Create();
        aes.Key = keyBytes;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        var ivBytes = new byte[IvSize];
        var cipherBytes = new byte[fullBytes.Length - IvSize];
        Buffer.BlockCopy(fullBytes, 0, ivBytes, 0, IvSize);
        Buffer.BlockCopy(fullBytes, IvSize, cipherBytes, 0, cipherBytes.Length);

        aes.IV = ivBytes;

        using var decryptor = aes.CreateDecryptor();
        using var msDecrypt = new MemoryStream(cipherBytes);
        using var csDecrypt = new CryptoStream(msDecrypt, decryptor, CryptoStreamMode.Read);
        using var srDecrypt = new StreamReader(csDecrypt);
        return srDecrypt.ReadToEnd();
    }

    private static byte[] CombineByteArray(byte[] iv, byte[] data)
    {
        var result = new byte[iv.Length + data.Length];
        Buffer.BlockCopy(iv, 0, result, 0, iv.Length);
        Buffer.BlockCopy(data, 0, result, iv.Length, data.Length);
        return result;
    }

    /// <summary>
    /// 获取共享密钥（实际应用中应该从安全配置读取）
    /// </summary>
    public static string GetSharedKey()
    {
        // TODO: 从安全配置读取或生成
        // 这里暂时使用固定密钥用于测试
        return "Aq1z+0Q5d+2h5x+3WfV4hZ6y7k8j9l0m1n2o3p4q5r6s7t8u9w" +
               "0a1b2c3d4e5f6g7h8i9j0k1l2m3n4o5p6q7r8s9t0u1v2w3w4";
    }
}
