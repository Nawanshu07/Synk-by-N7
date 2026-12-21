package com.nawanshu.automation;

import android.app.KeyguardManager;
import android.content.SharedPreferences;
import android.os.Build;
import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;
import android.util.Base64;
import java.nio.ByteBuffer;
import java.nio.charset.StandardCharsets;
import java.security.KeyStore;
import java.util.Arrays;
import javax.crypto.Cipher;
import javax.crypto.KeyGenerator;
import javax.crypto.spec.GCMParameterSpec;

// Never expose the account or password to the WebView.
final class TerminalLogin {
    private static final String ID="synk.ssh.login.v1";
    final String user;
    final byte[] password;

    TerminalLogin(String user,byte[] password){this.user=user;this.password=password;}

    static boolean unlocked(KeyguardManager guard){
        return Build.VERSION.SDK_INT>=28 && guard!=null && guard.isDeviceSecure() && !guard.isDeviceLocked();
    }
    static boolean exists(SharedPreferences prefs){return prefs.contains(ID);}
    private static KeyStore store() throws Exception {
        KeyStore store=KeyStore.getInstance("AndroidKeyStore");
        store.load(null);
        return store;
    }
    static synchronized void forget(SharedPreferences prefs){
        if(!exists(prefs))return;
        prefs.edit().remove(ID).apply();
        try{store().deleteEntry(ID);}catch(Exception ignored){}
    }
    static synchronized void save(SharedPreferences prefs,String binding,String user,byte[] password) throws Exception {
        byte[] name=user.getBytes(StandardCharsets.UTF_8);
        ByteBuffer plain=ByteBuffer.allocate(4+name.length+password.length);
        try{
            plain.putInt(name.length).put(name).put(password);
            KeyGenerator generator=KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES,"AndroidKeyStore");
            generator.init(new KeyGenParameterSpec.Builder(ID,KeyProperties.PURPOSE_ENCRYPT|KeyProperties.PURPOSE_DECRYPT)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM).setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
                .setUnlockedDeviceRequired(true).build());
            Cipher c=Cipher.getInstance("AES/GCM/NoPadding");
            c.init(Cipher.ENCRYPT_MODE,generator.generateKey());
            c.updateAAD(binding.getBytes(StandardCharsets.UTF_8));
            byte[] encrypted=c.doFinal(plain.array());
            byte[] iv=c.getIV();
            byte[] blob=ByteBuffer.allocate(iv.length+encrypted.length).put(iv).put(encrypted).array();
            prefs.edit().putString(ID,Base64.encodeToString(blob,Base64.NO_WRAP)).apply();
        }finally{Arrays.fill(plain.array(),(byte)0);}
    }
    static synchronized TerminalLogin read(SharedPreferences prefs,String binding){
        if(!exists(prefs))return null;
        byte[] clear=null;
        try{
            byte[] blob=Base64.decode(prefs.getString(ID,""),Base64.NO_WRAP);
            Cipher c=Cipher.getInstance("AES/GCM/NoPadding");
            c.init(Cipher.DECRYPT_MODE,store().getKey(ID,null),new GCMParameterSpec(128,blob,0,12));
            c.updateAAD(binding.getBytes(StandardCharsets.UTF_8));
            clear=c.doFinal(blob,12,blob.length-12);
            ByteBuffer data=ByteBuffer.wrap(clear);
            int length=data.getInt();
            return new TerminalLogin(new String(clear,4,length,StandardCharsets.UTF_8),Arrays.copyOfRange(clear,4+length,clear.length));
        }catch(Exception invalid){forget(prefs);return null;}
        finally{if(clear!=null)Arrays.fill(clear,(byte)0);}
    }
}
