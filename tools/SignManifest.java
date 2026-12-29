import java.io.Console;
import java.io.File;
import java.io.FileInputStream;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.security.KeyStore;
import java.security.PrivateKey;
import java.security.Signature;
import java.security.cert.Certificate;
import java.util.Base64;

/**
 * Firma latest.json con la clave privada del keystore de release.
 *
 * Uso:
 *   java SignManifest.java <keystore> <alias> <entrada.json> <salida.sig>
 *
 * La contrasena se lee de la variable de entorno HEXIUS_KEY_PASS o, si no
 * existe, se pide por consola. El archivo .sig contiene la firma SHA-256 with
 * RSA en Base64, que es exactamente lo que valida HexiusObbDownloader.
 */
public final class SignManifest {
    public static void main(String[] args) throws Exception {
        if (args.length != 4) {
            System.err.println("Uso: java SignManifest.java <keystore> <alias> <entrada.json> <salida.sig>");
            System.exit(2);
        }
        File keystoreFile = new File(args[0]);
        String alias = args[1];
        File inputFile = new File(args[2]);
        File outputFile = new File(args[3]);

        char[] password = readPassword();
        KeyStore ks = KeyStore.getInstance("PKCS12");
        FileInputStream in = new FileInputStream(keystoreFile);
        try {
            ks.load(in, password);
        } finally {
            in.close();
        }

        PrivateKey privateKey = (PrivateKey) ks.getKey(alias, password);
        if (privateKey == null) {
            throw new IllegalStateException("No se encontro la clave privada para el alias: " + alias);
        }
        Certificate certificate = ks.getCertificate(alias);
        if (certificate == null) {
            throw new IllegalStateException("No se encontro el certificado para el alias: " + alias);
        }

        byte[] data = Files.readAllBytes(inputFile.toPath());
        Signature signer = Signature.getInstance("SHA256withRSA");
        signer.initSign(privateKey);
        signer.update(data);
        byte[] signature = signer.sign();

        Signature verifier = Signature.getInstance("SHA256withRSA");
        verifier.initVerify(certificate.getPublicKey());
        verifier.update(data);
        if (!verifier.verify(signature)) {
            throw new IllegalStateException("La firma generada no se pudo verificar con la clave publica");
        }

        String base64 = Base64.getEncoder().encodeToString(signature);
        Files.write(outputFile.toPath(), (base64 + "\n").getBytes(StandardCharsets.US_ASCII));

        System.out.println("Firmado: " + inputFile.getName() + " -> " + outputFile.getName()
                + " (" + data.length + " bytes JSON, firma " + signature.length + " bytes)");
        System.out.println("Clave publica del keystore (Base64): "
                + Base64.getEncoder().encodeToString(certificate.getPublicKey().getEncoded()));
    }

    private static char[] readPassword() {
        String env = System.getenv("HEXIUS_KEY_PASS");
        if (env != null && env.length() > 0) {
            return env.toCharArray();
        }
        Console console = System.console();
        if (console != null) {
            char[] password = console.readPassword("Contrasena del keystore: ");
            if (password != null && password.length > 0) {
                return password;
            }
        }
        throw new IllegalStateException("Definir HEXIUS_KEY_PASS o ejecutar en una terminal interactiva");
    }
}
