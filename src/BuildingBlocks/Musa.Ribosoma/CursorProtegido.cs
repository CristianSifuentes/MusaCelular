using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace Musa.Ribosoma;

/// <summary>
/// El cursor del keyset, CIFRADO y FIRMADO con Data Protection (lección 5 del curso de Web API).
///
/// El cursor de <see cref="Cursor"/> es solo Base64Url: «VmFyZ2FzHzYw» se lee como «Vargas | 60». Eso ponía el apellido de
/// un cliente en la URL (logs del proxy, historial del navegador) y dejaba fabricar cursores a mano. IDataProtector cifra con
/// AES y autentica con HMAC: el cliente recibe un texto opaco que no puede leer ni alterar. Si lo toca, Unprotect lanza
/// CryptographicException y el ribosoma responde 400.
///
/// El «purpose» separa usos: un texto protegido para el cursor no sirve como cookie ni como otro secreto. No es una clave:
/// las claves viven en el anillo de Data Protection (Program.cs decide dónde se guardan).
/// </summary>
public static class CursorProtegido
{
    public const string Proposito = "Musa.Ribosoma.Cursor.v1";

    public static IDataProtector Protector(IDataProtectionProvider proveedor) => proveedor.CreateProtector(Proposito);

    public static string Proteger(IDataProtector protector, string valor, int id) => protector.Protect(Cursor.Codificar(valor, id));

    public static bool TryDesproteger(IDataProtector protector, string cursor, out string valor, out int id)
    {
        (valor, id) = ("", 0);
        try
        {
            return Cursor.TryDecodificar(protector.Unprotect(cursor), out valor, out id);
        }
        catch (CryptographicException)   // alterado, de otra aplicación, o firmado con una clave que ya no existe
        {
            return false;
        }
    }
}
