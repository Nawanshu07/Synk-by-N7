package com.nawanshu.automation;

import android.app.AlertDialog;
import android.app.KeyguardManager;
import android.widget.CheckBox;
import java.util.Arrays;
import android.text.InputType;
import android.util.Base64;
import android.view.WindowManager;
import android.webkit.JavascriptInterface;
import android.webkit.WebView;
import android.widget.EditText;
import android.widget.LinearLayout;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.util.concurrent.*;
import org.json.*;

public final class SshTerminal {
    private final Main app;
    private final WebView view;
    private final ExecutorService reader=Executors.newSingleThreadExecutor();
    private final ExecutorService writer=Executors.newSingleThreadExecutor();
    private volatile SshTransport current;
    private AlertDialog prompt;
    private volatile boolean disposed;
    SshTerminal(Main app,WebView view){ this.app=app; this.view=view; }
    private boolean unlocked(){return TerminalLogin.unlocked(app.getSystemService(KeyguardManager.class));}
    @JavascriptInterface public boolean remembered(){return TerminalLogin.exists(app.prefs);}
    @JavascriptInterface public void forget(){TerminalLogin.forget(app.prefs);}

    private void event(SshTransport conn,String kind,String value) {
        app.runOnUiThread(()->{
            if(disposed || app.web!=view || current!=conn)return;
            if(kind.equals("closed"))current=null;
            view.evaluateJavascript("window.synkTerminal?.("+JSONObject.quote(kind)+","+JSONObject.quote(value)+")",null);
        });
    }
    @JavascriptInterface public void open(int cols,int rows) {
        app.runOnUiThread(()->{
            if(disposed || current!=null || app.isFinishing() || !app.hasWindowFocus())return;
            SshTransport conn=new SshTransport();
            current=conn;
            String address=app.ip;
            String pairing=app.pin+"|"+app.token;
            reader.execute(()->{
                try {
                    Main.Reply reply=app.request("sshinfo","{}");
                    if(reply.status==401)forget();
                    if(reply.status!=200)throw new IOException();
                    JSONObject info=new JSONObject(reply.body);
                    JSONArray keys=info.getJSONArray("keys");
                    if(keys.length()==0){event(conn,"closed","Start OpenSSH Server on your PC first.");return;}
                    StringBuilder known=new StringBuilder();
                    for(int i=0;i<keys.length();i++)known.append(address).append(" ").append(keys.getString(i)).append("\n");
                    String binding=pairing+"|"+known;
                    if(disposed || current!=conn)return;
                    TerminalLogin saved=unlocked()?TerminalLogin.read(app.prefs,binding):null;
                    if(saved!=null){
                        connect(conn,address,known.toString(),cols,rows,binding,saved.user,saved.password,false,true);
                    }else app.runOnUiThread(()->login(conn,address,known.toString(),cols,rows,binding));
                } catch(Exception e){event(conn,"closed","Could not verify the PC. Check the Synk connection.");}
            });
        });
    }
    private void login(SshTransport conn,String address,String known,int cols,int rows,String binding) {
        if(disposed || current!=conn || app.isFinishing())return;
        LinearLayout fields=new LinearLayout(app);
        fields.setOrientation(LinearLayout.VERTICAL);
        int pad=app.dp(22);
        fields.setPadding(pad,0,pad,0);
        EditText name=new EditText(app), secret=new EditText(app);
        name.setHint("Windows username");
        name.setSingleLine(true);
        name.setInputType(InputType.TYPE_CLASS_TEXT | InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS);
        secret.setHint("Windows password");
        secret.setSingleLine(true);
        secret.setInputType(InputType.TYPE_CLASS_TEXT | InputType.TYPE_TEXT_VARIATION_PASSWORD);
        fields.addView(name);fields.addView(secret);
        CheckBox remember=new CheckBox(app);
        remember.setEnabled(unlocked());
        remember.setText(remember.isEnabled()?"Remember on this phone":"Remember requires Android 9+ and a screen lock");
        fields.addView(remember);
        prompt=new AlertDialog.Builder(app).setTitle("Sign in to Windows")
            .setMessage("SSH  ·  "+address+"\nUse your account password, not a Windows Hello PIN.")
            .setView(fields).setNegativeButton("Cancel",(d,i)->event(conn,"closed",""))
            .setOnCancelListener(d->event(conn,"closed",""))
            .setPositiveButton("Connect",(d,i)->{
                String user=name.getText().toString().trim();
                if(user.isEmpty() || secret.length()==0){secret.setText("");event(conn,"closed","Enter a username and password.");return;}
                byte[] bytes=secret.getText().toString().getBytes(StandardCharsets.UTF_8);
                secret.setText("");
                boolean save=remember.isChecked();
                reader.execute(()->connect(conn,address,known,cols,rows,binding,user,bytes,save,false));
            }).create();
        prompt.getWindow().addFlags(WindowManager.LayoutParams.FLAG_SECURE);
        prompt.setOnDismissListener(d->{secret.setText("");prompt=null;});
        prompt.show();
    }
    private void connect(SshTransport conn,String address,String known,int cols,int rows,String binding,
                         String user,byte[] bytes,boolean save,boolean saved){
        if(disposed || current!=conn || (saved && !unlocked())){
            Arrays.fill(bytes,(byte)0);
            event(conn,"closed","Unlock your phone to connect.");
            return;
        }
        byte[] copy=save?bytes.clone():null;
        try(InputStream output=conn.connect(address,known,user,bytes,cols,rows)){
            if(save){
                try{
                    synchronized(TerminalLogin.class){
                        if(current==conn && !disposed && unlocked() && binding.equals(app.pin+"|"+app.token+"|"+known))
                            TerminalLogin.save(app.prefs,binding,user,copy);
                    }
                }catch(Exception e){
                    app.runOnUiThread(()->android.widget.Toast.makeText(app,"Connected, but sign-in could not be saved.",android.widget.Toast.LENGTH_LONG).show());
                }finally{Arrays.fill(copy,(byte)0);}
            }
            event(conn,"ready","");
            byte[] buffer=new byte[8192];
            int n;
            while(current==conn && (n=output.read(buffer))!=-1)
                event(conn,"data",Base64.encodeToString(buffer,0,n,Base64.NO_WRAP));
            event(conn,"closed","Session ended.");
        }catch(Exception e){
            String msg=String.valueOf(e.getMessage());
            if(saved && msg.contains("Auth fail") && current==conn){
                forget();
                event(conn,"closed","Saved sign-in expired. Sign in again.");
                return;
            }
            event(conn,"closed",msg.contains("Auth fail")?"Windows sign-in failed. Check your account details.":
              msg.toLowerCase().contains("hostkey")?"SSH identity mismatch. Check the PC host keys.":
              "SSH connection failed. Check OpenSSH Server and port 22 on your private network.");
        }finally{if(copy!=null)Arrays.fill(copy,(byte)0);conn.close();}
    }
    @JavascriptInterface public void input(String data){
        SshTransport conn=current;
        if(disposed || conn==null || data==null || data.length()>65536)return;
        writer.execute(()->{try{conn.write(data);}catch(IOException e){conn.close();event(conn,"closed","Connection lost.");}});
    }
    @JavascriptInterface public void resize(int cols,int rows){
        SshTransport conn=current;
        if(!disposed && conn!=null)writer.execute(()->conn.resize(cols,rows));
    }
    @JavascriptInterface public void disconnect(){app.runOnUiThread(this::close);}
    void close(){
        if(prompt!=null)prompt.dismiss();
        SshTransport conn=current;
        if(conn==null)return;
        event(conn,"closed","Disconnected.");
        current=null;
        app.pool.execute(conn::close);
    }
    void dispose(){disposed=true;close();reader.shutdownNow();writer.shutdownNow();}
}
