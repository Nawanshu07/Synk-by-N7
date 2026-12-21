package com.nawanshu.automation;

import com.jcraft.jsch.*;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.util.Arrays;

// Outbound SSH only. The trusted host key list comes from Synk's pinned HTTPS connection.
final class SshTransport implements Closeable {
    private volatile Session session;
    private volatile ChannelShell shell;
    private volatile OutputStream input;
    private volatile boolean closed;

    InputStream connect(String address, String publicKeys, String user, byte[] password, int cols, int rows) throws Exception {
        try {
            if (closed || publicKeys.trim().isEmpty()) throw new IOException("No host key");
            JSch client = new JSch();
            client.setKnownHosts(new ByteArrayInputStream(publicKeys.getBytes(StandardCharsets.US_ASCII)));
            Session s = client.getSession(user, address, 22);
            session = s;
            s.setConfig("StrictHostKeyChecking","yes");
            s.setConfig("PreferredAuthentications","password");
            s.setConfig("server_host_key","ecdsa-sha2-nistp256,rsa-sha2-512,rsa-sha2-256");
            s.setConfig("kex","ecdh-sha2-nistp256,ecdh-sha2-nistp384,diffie-hellman-group14-sha256");
            s.setConfig("cipher.c2s","aes128-ctr,aes256-ctr");
            s.setConfig("cipher.s2c","aes128-ctr,aes256-ctr");
            s.setServerAliveInterval(15000);
            s.setServerAliveCountMax(2);
            s.setPassword(password);
            if (closed) throw new IOException();
            s.connect(10000);
            if (closed) throw new IOException();
            ChannelShell channel = (ChannelShell)s.openChannel("shell");
            shell = channel;
            channel.setPtyType("xterm-256color", cols, rows, 0, 0);
            InputStream output=channel.getInputStream();
            input=channel.getOutputStream();
            channel.connect(8000);
            if (closed) throw new IOException();
            return output;
        } catch (Exception e) {
            close();
            throw e;
        } finally { Arrays.fill(password,(byte)0); }
    }
    void resize(int cols,int rows) {
        ChannelShell c=shell;
        if (!closed && c!=null && c.isConnected()) c.setPtySize(cols,rows,0,0);
    }
    void write(String data) throws IOException {
        OutputStream out=input;
        if (closed || out==null) return;
        out.write(data.getBytes(StandardCharsets.UTF_8));
        out.flush();
    }
    public void close() {
        closed=true;
        Session s=session;
        if (s!=null) s.disconnect();
    }
}
