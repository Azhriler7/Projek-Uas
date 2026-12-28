using System;
using UnityEngine;

// Hanya ciphertext dan IV masuk PlayerPrefs. Kunci AES milik aplikasi
// tetap di Android Keystore. Editor hanya memakai nilai sementara.
internal static class RakuKeyStore
{
    private const string Preference = "Raku.Gemini.Encrypted.v1";
    private static string _current;
    public static bool Temporary { get; private set; }

    public static string Current
    {
        get
        {
            if (_current != null) return _current;
            _current = "";
#if UNITY_ANDROID && !UNITY_EDITOR
            string saved = PlayerPrefs.GetString(Preference, "");
            if (saved.Length > 0)
            {
                try { _current = Decrypt(saved); }
                catch (Exception)
                {
                    // Misalnya data dipulihkan ke HP lain tanpa kunci Keystore.
                    Debug.LogWarning("[Raku] Masukkan kembali API key di Pengaturan.");
                }
            }
#endif
            return _current;
        }
    }

    public static void Set(string value)
    {
        _current = value;
        Temporary = value.Length > 0;
#if UNITY_ANDROID && !UNITY_EDITOR
        PlayerPrefs.DeleteKey(Preference);
        try
        {
            if (value.Length > 0) PlayerPrefs.SetString(Preference, Encrypt(value));
            PlayerPrefs.Save();
            Temporary = false;
        }
        catch (Exception)
        {
            PlayerPrefs.DeleteKey(Preference);
            Debug.LogWarning("[Raku] Penyimpanan kunci di perangkat tidak tersedia.");
        }
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private const string Alias = "Raku.Gemini.AES.v1";
    private const string Provider = "AndroidKeyStore";

    private static AndroidJavaObject GetKey(bool create)
    {
        using (var type = new AndroidJavaClass("java.security.KeyStore"))
        using (var store = type.CallStatic<AndroidJavaObject>("getInstance", Provider))
        {
            store.Call("load", new object[] { null });
            if (store.Call<bool>("containsAlias", Alias))
                return store.Call<AndroidJavaObject>("getKey", Alias, null);
            if (!create) throw new InvalidOperationException();

            using (var generatorType = new AndroidJavaClass("javax.crypto.KeyGenerator"))
            using (var generator = generatorType.CallStatic<AndroidJavaObject>("getInstance", "AES", Provider))
            using (var builder = new AndroidJavaObject("android.security.keystore.KeyGenParameterSpec$Builder", Alias, 3))
            {
                // PURPOSE_ENCRYPT | PURPOSE_DECRYPT
                builder.Call<AndroidJavaObject>("setBlockModes", (object)new[] { "GCM" }).Dispose();
                builder.Call<AndroidJavaObject>("setEncryptionPaddings", (object)new[] { "NoPadding" }).Dispose();
                using (var spec = builder.Call<AndroidJavaObject>("build"))
                    generator.Call("init", spec);
                return generator.Call<AndroidJavaObject>("generateKey");
            }
        }
    }

    private static sbyte[] JavaBytes(byte[] input)
    {
        var result = new sbyte[input.Length];
        Buffer.BlockCopy(input, 0, result, 0, input.Length);
        return result;
    }

    private static byte[] Bytes(sbyte[] input)
    {
        var result = new byte[input.Length];
        Buffer.BlockCopy(input, 0, result, 0, input.Length);
        return result;
    }

    private static string Encrypt(string value)
    {
        using (var key = GetKey(true))
        using (var type = new AndroidJavaClass("javax.crypto.Cipher"))
        using (var cipher = type.CallStatic<AndroidJavaObject>("getInstance", "AES/GCM/NoPadding"))
        {
            cipher.Call("init", 1, key);
            var bytes = System.Text.Encoding.UTF8.GetBytes(value);
            var encrypted = cipher.Call<sbyte[]>("doFinal", JavaBytes(bytes));
            var iv = cipher.Call<sbyte[]>("getIV");
            return Convert.ToBase64String(Bytes(iv)) + "." + Convert.ToBase64String(Bytes(encrypted));
        }
    }

    private static string Decrypt(string saved)
    {
        string[] parts = saved.Split('.');
        if (parts.Length != 2) throw new FormatException();
        var iv = JavaBytes(Convert.FromBase64String(parts[0]));
        var encrypted = JavaBytes(Convert.FromBase64String(parts[1]));
        using (var key = GetKey(false))
        using (var type = new AndroidJavaClass("javax.crypto.Cipher"))
        using (var cipher = type.CallStatic<AndroidJavaObject>("getInstance", "AES/GCM/NoPadding"))
        using (var spec = new AndroidJavaObject("javax.crypto.spec.GCMParameterSpec", 128, iv))
        {
            cipher.Call("init", 2, key, spec);
            var plain = cipher.Call<sbyte[]>("doFinal", encrypted);
            return System.Text.Encoding.UTF8.GetString(Bytes(plain));
        }
    }
#endif
}
