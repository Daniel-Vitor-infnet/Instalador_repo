using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace RepoModManager
{
    internal enum ModoTravaConfig : byte
    {
        Neutro = 0,
        Imutavel = 1, // So o Git muda (travado p/ todos no jogo)
        Admin = 2     // Nem o Git muda no PC do Admin (travado p/ jogadores; so Admin altera)
    }

    internal sealed class RegraTravaConfig
    {
        public string Guid { get; set; } = "";
        public string CfgFile { get; set; } = "";
        public string Section { get; set; } = "";
        public string Key { get; set; } = "";
        public ModoTravaConfig Modo { get; set; } = ModoTravaConfig.Neutro;

        public bool EhArquivoInteiro => Key == "*";
    }

    internal static class NetRulesCodec
    {
        private static readonly byte[] Magic = { (byte)'N', (byte)'R', (byte)'0', (byte)'1' };
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        public static byte[] Encode(List<RegraTravaConfig> regras, string secretKey)
        {
            byte[] compressed;
            using (var ms = new MemoryStream())
            {
                using (var gz = new GZipStream(ms, CompressionMode.Compress, true))
                using (var bw = new BinaryWriter(gz, Utf8NoBom))
                {
                    bw.Write((byte)1);
                    int count = regras != null ? regras.Count : 0;
                    bw.Write(count);
                    if (regras != null)
                    {
                        foreach (var r in regras)
                        {
                            bw.Write(r.Guid ?? "");
                            bw.Write(r.CfgFile ?? "");
                            bw.Write(r.Section ?? "");
                            bw.Write(r.Key ?? "");
                            bw.Write((byte)r.Modo);
                        }
                    }
                }
                compressed = ms.ToArray();
            }

            byte[] obfuscated = XorWithKeyStream(compressed, secretKey);
            byte[] mac = ComputeHmac(obfuscated, secretKey);

            byte[] finalBytes = new byte[Magic.Length + mac.Length + obfuscated.Length];
            Buffer.BlockCopy(Magic, 0, finalBytes, 0, Magic.Length);
            Buffer.BlockCopy(mac, 0, finalBytes, Magic.Length, mac.Length);
            Buffer.BlockCopy(obfuscated, 0, finalBytes, Magic.Length + mac.Length, obfuscated.Length);
            return finalBytes;
        }

        public static bool TryDecode(byte[] data, string secretKey, out List<RegraTravaConfig> regras)
        {
            regras = new List<RegraTravaConfig>();
            if (data == null || data.Length <= Magic.Length + 32)
                return false;

            for (int i = 0; i < Magic.Length; i++)
                if (data[i] != Magic[i]) return false;

            byte[] macLido = new byte[32];
            Buffer.BlockCopy(data, Magic.Length, macLido, 0, 32);

            int payloadLen = data.Length - Magic.Length - 32;
            byte[] obfuscated = new byte[payloadLen];
            Buffer.BlockCopy(data, Magic.Length + 32, obfuscated, 0, payloadLen);

            byte[] macEsperado = ComputeHmac(obfuscated, secretKey);
            int diff = 0;
            for (int i = 0; i < 32; i++) diff |= macLido[i] ^ macEsperado[i];
            if (diff != 0) return false;

            try
            {
                byte[] compressed = XorWithKeyStream(obfuscated, secretKey);
                using (var ms = new MemoryStream(compressed))
                using (var gz = new GZipStream(ms, CompressionMode.Decompress))
                using (var br = new BinaryReader(gz, Utf8NoBom))
                {
                    if (br.ReadByte() != 1) return false;
                    int count = br.ReadInt32();
                    if (count < 0 || count > 25000) return false;

                    regras = new List<RegraTravaConfig>(count);
                    for (int i = 0; i < count; i++)
                    {
                        var r = new RegraTravaConfig
                        {
                            Guid = br.ReadString(),
                            CfgFile = br.ReadString().Replace('\\', '/'),
                            Section = br.ReadString(),
                            Key = br.ReadString(),
                            Modo = (ModoTravaConfig)br.ReadByte()
                        };
                        if (r.Modo == ModoTravaConfig.Imutavel || r.Modo == ModoTravaConfig.Admin)
                            regras.Add(r);
                    }
                }
                return true;
            }
            catch
            {
                regras = new List<RegraTravaConfig>();
                return false;
            }
        }

        private static byte[] ComputeHmac(byte[] data, string key)
        {
            using (var hmac = new HMACSHA256(Utf8NoBom.GetBytes(key + "|NR01_MAC")))
                return hmac.ComputeHash(data);
        }

        private static byte[] XorWithKeyStream(byte[] input, string key)
        {
            byte[] output = new byte[input.Length];
            byte[] seed = Utf8NoBom.GetBytes(key + "|NR01_XOR");
            using (var sha = SHA256.Create())
            {
                int pos = 0, blockIdx = 0;
                while (pos < input.Length)
                {
                    byte[] blockInput = new byte[seed.Length + 4];
                    Buffer.BlockCopy(seed, 0, blockInput, 0, seed.Length);
                    blockInput[seed.Length] = (byte)(blockIdx & 0xFF);
                    blockInput[seed.Length + 1] = (byte)((blockIdx >> 8) & 0xFF);
                    blockInput[seed.Length + 2] = (byte)((blockIdx >> 16) & 0xFF);
                    blockInput[seed.Length + 3] = (byte)((blockIdx >> 24) & 0xFF);
                    byte[] mask = sha.ComputeHash(blockInput);

                    int len = Math.Min(mask.Length, input.Length - pos);
                    for (int i = 0; i < len; i++)
                        output[pos + i] = (byte)(input[pos + i] ^ mask[i]);

                    pos += len;
                    blockIdx++;
                }
            }
            return output;
        }
    }
}
