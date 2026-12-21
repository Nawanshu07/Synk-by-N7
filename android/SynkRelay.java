package com.nawanshu.automation;

import android.util.Base64;
import java.io.*;
import java.net.URL;
import java.security.SecureRandom;
import javax.crypto.Cipher;
import javax.crypto.spec.GCMParameterSpec;
import javax.crypto.spec.SecretKeySpec;
import javax.net.ssl.HttpsURLConnection;
import org.json.JSONObject;
import static java.nio.charset.StandardCharsets.UTF_8;

final class SynkRelay {
    private static final String ENDPOINT = "https://synk-n7-relay.nawanshusharma05.workers.dev/exchange";
    private static final int FLAGS = Base64.NO_WRAP | Base64.NO_PADDING | Base64.URL_SAFE;
    private static final SecureRandom random = new SecureRandom();
    private static volatile String current = "";

    private static JSONObject post(JSONObject message) throws Exception {
        HttpsURLConnection c = (HttpsURLConnection)new URL(ENDPOINT).openConnection();
        try {
            c.setConnectTimeout(12000);
            c.setReadTimeout(35000);
            c.setInstanceFollowRedirects(false);
            c.setRequestMethod("POST");
            c.setDoOutput(true);
            c.setRequestProperty("Content-Type", "application/json");
            byte[] data = message.toString().getBytes(UTF_8);
            c.setFixedLengthStreamingMode(data.length);
            try (OutputStream out = c.getOutputStream()) { out.write(data); }
            int status = c.getResponseCode();
            if (status != 409 && status != 200) throw new IOException("Relay unavailable");
            try (InputStream in = status == 409 ? c.getErrorStream() : c.getInputStream()) {
                ByteArrayOutputStream result = new ByteArrayOutputStream();
                byte[] buffer = new byte[8192];
                int n;
                while ((n = in.read(buffer)) != -1) {
                    if (result.size() + n > 4200000) throw new IOException("Reply too large");
                    result.write(buffer, 0, n);
                }
                JSONObject reply = new JSONObject(result.toString("UTF-8"));
                if (status == 409) {
                    String epoch = reply.getString("epoch");
                    if (!epoch.matches("[A-Za-z0-9_-]{43}")) throw new IOException();
                    return new JSONObject().put("epoch", epoch);
                }
                return new JSONObject().put("box", reply.getString("box"));
            }
        } finally { c.disconnect(); }
    }

    static Main.Reply request(String channel, String key, String token, String name, String data) throws Exception {
        JSONObject routing = new JSONObject().put("channel", channel);
        String saved = current;
        String epoch = saved.startsWith(channel + ":") ? saved.substring(channel.length()+1)
                : post(routing).getString("epoch");
        current = channel + ":" + epoch;
        SecretKeySpec secret = new SecretKeySpec(Base64.decode(key, FLAGS), "AES");
        for (int attempt = 0; attempt < 2; attempt++) {
            JSONObject payload = new JSONObject().put("name", name).put("data", new JSONObject(data))
                    .put("token", token).put("time", System.currentTimeMillis());
            byte[] iv = new byte[12];
            random.nextBytes(iv);
            Cipher enc = Cipher.getInstance("AES/GCM/NoPadding");
            enc.init(Cipher.ENCRYPT_MODE, secret, new GCMParameterSpec(128, iv));
            enc.updateAAD(("synk/1/request/" + epoch).getBytes(UTF_8));
            ByteArrayOutputStream frame = new ByteArrayOutputStream();
            frame.write(iv);
            frame.write(enc.doFinal(payload.toString().getBytes(UTF_8)));
            JSONObject reply = post(routing.put("epoch", epoch).put("box", Base64.encodeToString(frame.toByteArray(), FLAGS)));
            if (reply.has("epoch")) {
                epoch = reply.getString("epoch");
                current = channel + ":" + epoch;
                // Refresh a stale connection only for reads. Never resend an action automatically.
                if (name.equals("state")) continue;
                throw new IOException("Connection changed");
            }
            byte[] box = Base64.decode(reply.getString("box"), FLAGS);
            if (box.length < 29) throw new IOException();
            Cipher dec = Cipher.getInstance("AES/GCM/NoPadding");
            dec.init(Cipher.DECRYPT_MODE, secret, new GCMParameterSpec(128, box, 0, 12));
            dec.updateAAD(("synk/1/reply/" + epoch + "/" + Base64.encodeToString(iv, FLAGS)).getBytes(UTF_8));
            JSONObject result = new JSONObject(new String(dec.doFinal(box, 12, box.length-12), UTF_8));
            return new Main.Reply(result.getInt("status"), result.getJSONObject("body").toString());
        }
        throw new IOException("Reconnecting");
    }
}
