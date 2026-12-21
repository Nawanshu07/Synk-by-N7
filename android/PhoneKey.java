package com.nawanshu.automation;

import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;
import android.util.Base64;
import java.nio.charset.StandardCharsets;
import java.security.*;
import java.security.spec.ECGenParameterSpec;

final class PhoneKey {
    private static final String ALIAS="synk.cmd.phone.v1";
    static String create() throws Exception {
        KeyPairGenerator gen=KeyPairGenerator.getInstance("EC","AndroidKeyStore");
        gen.initialize(new KeyGenParameterSpec.Builder(ALIAS,KeyProperties.PURPOSE_SIGN)
            .setAlgorithmParameterSpec(new ECGenParameterSpec("secp256r1"))
            .setDigests(KeyProperties.DIGEST_SHA256).build());
        return Base64.encodeToString(gen.generateKeyPair().getPublic().getEncoded(),Base64.NO_WRAP);
    }
    static String code(String key) throws Exception {
        byte[] hash=MessageDigest.getInstance("SHA-256").digest(key.getBytes(StandardCharsets.US_ASCII));
        return String.format("%02X%02X %02X%02X",hash[0],hash[1],hash[2],hash[3]);
    }
    static String sign(String challenge) {
        if(challenge==null || !challenge.matches("[A-Za-z0-9_-]{43}"))return "";
        try{
            KeyStore store=KeyStore.getInstance("AndroidKeyStore");
            store.load(null);
            Signature sig=Signature.getInstance("SHA256withECDSA");
            sig.initSign((PrivateKey)store.getKey(ALIAS,null));
            sig.update(("Synk CMD v1:"+challenge).getBytes(StandardCharsets.US_ASCII));
            return Base64.encodeToString(sig.sign(),Base64.NO_WRAP);
        }catch(Exception e){return "";}
    }
}
