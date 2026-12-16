using System.Security.AccessControl;
using System.Security.Principal;
using System.Security.Cryptography;
using System.Text.Json.Serialization;
namespace ModDeck;
public sealed class Vault:IDisposable
{
    readonly byte[] key;
    readonly byte[] salt;
    const int Rounds=600000;
    static readonly byte[] Header="MDK1"u8.ToArray();
    public static void Restrict(string home){
        var d=Directory.CreateDirectory(home);
        if(d.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new Exception("数据目录不能是联接点。");
        var owner=WindowsIdentity.GetCurrent().User!;
        var security=new DirectorySecurity();

        security.SetAccessRuleProtection(true,false);
        security.AddAccessRule(new FileSystemAccessRule(owner,FileSystemRights.FullControl,
            InheritanceFlags.ObjectInherit|InheritanceFlags.ContainerInherit,PropagationFlags.None,AccessControlType.Allow));
        d.SetAccessControl(security);
    }
    public const int Minimum=6;
    public Vault(ReadOnlySpan<char> password,string db,bool fresh=false){
        if(password.Length<Minimum||password.Trim().IsEmpty)throw new ArgumentException("独立口令至少需要 6 个字符。");
        if(!fresh&&File.Exists(db)){
            using var stream=File.OpenRead(db);
            byte[] h=new byte[20];stream.ReadExactly(h);
            if(!h.AsSpan(0,4).SequenceEqual(Header))throw new CryptographicException();
            salt=h[4..];
        }else salt=RandomNumberGenerator.GetBytes(16);
        key=new byte[32];
        Rfc2898DeriveBytes.Pbkdf2(password,salt,key,Rounds,HashAlgorithmName.SHA256);
    }
    public byte[] Seal(byte[] clear){
        byte[] container=new byte[12+16+clear.Length];
        try{
            RandomNumberGenerator.Fill(container.AsSpan(0,12));
            using var cipher=new AesGcm(key,16);
            cipher.Encrypt(container.AsSpan(0,12),clear,container.AsSpan(28),container.AsSpan(12,16),Header);
            return [..Header,..salt,..ProtectedData.Protect(container,salt,DataProtectionScope.CurrentUser)];
        }finally{CryptographicOperations.ZeroMemory(clear);}
    }
    public byte[] Open(byte[] file){
        var container=ProtectedData.Unprotect(file[20..],salt,DataProtectionScope.CurrentUser);
        byte[] clear=new byte[container.Length-28];
        using var cipher=new AesGcm(key,16);
        cipher.Decrypt(container.AsSpan(0,12),container.AsSpan(28),container.AsSpan(12,16),clear,Header);
        return clear;
    }
    public void ReplaceWith(Vault other){
        other.key.CopyTo(key,0);
        other.salt.CopyTo(salt,0);
    }
    public void Dispose()=>CryptographicOperations.ZeroMemory(key);
}
