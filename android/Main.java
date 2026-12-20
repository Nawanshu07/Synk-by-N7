package com.nawanshu.automation;
import android.app.*;
import android.os.*;
import android.content.*;
import android.view.*;
import android.widget.*;
import android.webkit.*;
import android.hardware.Camera;
import android.graphics.Color;
import android.Manifest;
import com.google.zxing.*;
import com.google.zxing.common.HybridBinarizer;
import com.google.zxing.qrcode.QRCodeReader;
import javax.net.ssl.*;
import java.util.concurrent.*;
import java.security.*;
import java.security.cert.*;
import java.io.*;
import java.net.*;
import org.json.*;

public class Main extends Activity {
 SharedPreferences prefs;
 Camera camera;
 WebView web;
 ExecutorService pool=Executors.newFixedThreadPool(3);
 volatile String ip,pin,token;
 boolean scanning;
 int dp(int n){return Math.round(n*getResources().getDisplayMetrics().density);}
 protected void onCreate(Bundle b){
  super.onCreate(b);
  prefs=getSharedPreferences("hub",MODE_PRIVATE);
  ip=prefs.getString("ip","");pin=prefs.getString("pin","");token=prefs.getString("token","");
  getWindow().setStatusBarColor(0xff1d1d20);
  if(token.isEmpty())home("");else editor();
 }
 void display(View view){
  FrameLayout frame=new FrameLayout(this);frame.setBackgroundColor(0xff1d1d20);
  frame.setOnApplyWindowInsetsListener((v,i)->{v.setPadding(i.getSystemWindowInsetLeft(),i.getSystemWindowInsetTop(),i.getSystemWindowInsetRight(),i.getSystemWindowInsetBottom());return i;});
  frame.addView(view);setContentView(frame);
 }
 TextView label(LinearLayout l,String s,int size,int color){
  TextView t=new TextView(this);t.setText(s);t.setTextSize(size);t.setTextColor(color);t.setPadding(0,dp(10),0,dp(12));l.addView(t);return t;
 }
 void home(String error){
  stopCamera();web=null;
  ScrollView scroll=new ScrollView(this);
  LinearLayout l=new LinearLayout(this);l.setOrientation(LinearLayout.VERTICAL);l.setPadding(dp(26),dp(54),dp(26),dp(28));scroll.addView(l);
  ImageView brand=new ImageView(this);
  brand.setImageResource(R.drawable.synk_word);
  brand.setContentDescription("Synk");
  LinearLayout.LayoutParams box=new LinearLayout.LayoutParams(dp(142),dp(52));
  box.bottomMargin=dp(18);
  l.addView(brand,box);
  label(l,"Connect to your PC",27,Color.WHITE).setTypeface(null,1);
  label(l,"On your PC, open Devices and choose Show Android QR. Use the same Wi-Fi or a shared Tailscale network. Only scan a code from your own PC.",16,0xffc6c6cc);
  Button scan=new Button(this);scan.setText("Scan QR code");scan.setAllCaps(false);scan.setTextColor(0xff28140d);scan.setBackgroundTintList(android.content.res.ColorStateList.valueOf(0xffff7145));l.addView(scan);
  scan.setOnClickListener(v->{if(checkSelfPermission(Manifest.permission.CAMERA)!=0)requestPermissions(new String[]{Manifest.permission.CAMERA},1);else scan();});
  label(l,"Or paste the pairing link",14,0xffc6c6cc);
  EditText input=new EditText(this);input.setSingleLine();input.setHint("AUT1|…");input.setInputType(129);l.addView(input);
  Button pair=new Button(this);pair.setText("Connect");pair.setAllCaps(false);l.addView(pair);
  pair.setOnClickListener(v->pair(input.getText().toString().trim()));
  if(!error.isEmpty())label(l,error,14,0xffffa183);
  display(scroll);
 }
 public void onRequestPermissionsResult(int code,String[] p,int[] r){if(r.length>0&&r[0]==0)scan();else home("Camera unavailable. Paste your link instead.");}
 void stopCamera(){scanning=false;if(camera!=null){camera.setPreviewCallback(null);camera.stopPreview();camera.release();camera=null;}}
 protected void onPause(){super.onPause();if(scanning)home("");}
 public void onBackPressed(){if(scanning)home("");else if(web!=null)web.evaluateJavascript("document.querySelector('dialog[open] button[aria-label=Close]')?.click()",null);else super.onBackPressed();}
 protected void onDestroy(){stopCamera();pool.shutdownNow();super.onDestroy();}
 void scan(){
  SurfaceView v=new SurfaceView(this);scanning=true;
  v.getHolder().addCallback(new SurfaceHolder.Callback(){
   public void surfaceChanged(SurfaceHolder h,int f,int w,int d){}
   public void surfaceDestroyed(SurfaceHolder h){stopCamera();}
   public void surfaceCreated(SurfaceHolder h){
    try{
     camera=Camera.open();camera.setDisplayOrientation(90);
     Camera.Parameters p=camera.getParameters();
     if(p.getSupportedFocusModes().contains("continuous-picture"))p.setFocusMode("continuous-picture");
     camera.setParameters(p);camera.setPreviewDisplay(h);camera.startPreview();
     camera.setOneShotPreviewCallback(Main.this::decode);
    }catch(Exception e){home("Camera unavailable. Paste your link instead.");}
   }
  });display(v);
 }
 void decode(byte[] bytes,Camera c){
  if(camera!=c)return;
  Camera.Size size=c.getParameters().getPreviewSize();
  pool.execute(()->{
   try{
    LuminanceSource y=new PlanarYUVLuminanceSource(bytes,size.width,size.height,0,0,size.width,size.height,false);
    String code=new QRCodeReader().decode(new BinaryBitmap(new HybridBinarizer(y))).getText();
    runOnUiThread(()->{if(camera==c)pair(code);});
   }catch(Exception e){runOnUiThread(()->{if(camera==c)c.setOneShotPreviewCallback(this::decode);});}
  });
 }
 void pair(String link){
  stopCamera();
  String[] a=link.split("[|]");
  if(a.length!=4||!a[0].equals("AUT1")||!a[1].matches("[0-9.]{7,15}")||!a[2].matches("[a-f0-9]{64}")||!a[3].matches("[a-zA-Z0-9_-]{43}")){home("Use the Android QR from Devices.");return;}
  ip=a[1];pin=a[2];token="";
  ProgressBar progress=new ProgressBar(this);FrameLayout center=new FrameLayout(this);center.addView(progress,new FrameLayout.LayoutParams(dp(42),dp(42),17));display(center);
  pool.execute(()->{
   try{
    JSONObject data=new JSONObject(request("pair",new JSONObject().put("code",a[3]).toString()).body);
    if(data.has("error")){runOnUiThread(()->home(data.optString("error")));return;}
    token=data.getString("token");
    prefs.edit().putString("token",token).putString("ip",ip).putString("pin",pin).apply();
    runOnUiThread(this::editor);
   }catch(Exception e){runOnUiThread(()->home("Could not connect. Check the network and PC firewall, then create a fresh QR."));}
  });
 }
 static class Reply{int status;String body;Reply(int s,String b){status=s;body=b;}}
 Reply request(String action,String data)throws Exception{
  final String expected=pin;
  X509TrustManager trust=new X509TrustManager(){
   public X509Certificate[] getAcceptedIssuers(){return new X509Certificate[0];}
   public void checkClientTrusted(X509Certificate[] c,String t)throws CertificateException{throw new CertificateException();}
   public void checkServerTrusted(X509Certificate[] c,String t)throws CertificateException{
    c[0].checkValidity();
    try{byte[] hash=MessageDigest.getInstance("SHA-256").digest(c[0].getEncoded());
     StringBuilder b=new StringBuilder();for(byte x:hash)b.append(String.format("%02x",x&255));
     if(!expected.equals(b.toString()))throw new CertificateException();
    }catch(GeneralSecurityException e){throw new CertificateException(e);}
   }
  };
  SSLContext tls=SSLContext.getInstance("TLS");tls.init(null,new TrustManager[]{trust},null);
  HttpsURLConnection con=(HttpsURLConnection)new URL("https://"+ip+":47832/api/"+action).openConnection(Proxy.NO_PROXY);
  try{
   con.setSSLSocketFactory(tls.getSocketFactory());con.setInstanceFollowRedirects(false);
   con.setConnectTimeout(5000);con.setReadTimeout(10000);con.setDoOutput(true);
   con.setRequestProperty("Content-Type","application/json");con.setRequestProperty("Authorization","Bearer "+token);
   try(OutputStream out=con.getOutputStream()){out.write(data.getBytes("UTF-8"));}
   int status=con.getResponseCode();
   try(InputStream stream=status==200?con.getInputStream():con.getErrorStream()){
    ByteArrayOutputStream out=new ByteArrayOutputStream();byte[] bytes=new byte[8192];int n;
    while((n=stream.read(bytes))!=-1)out.write(bytes,0,n);
    return new Reply(status,out.toString("UTF-8"));
   }
  }finally{con.disconnect();}
 }
 public class Bridge{
  @JavascriptInterface public void post(String id,String action,String body){
   if(!action.matches("[a-z]+"))return;
   pool.execute(()->{
    Reply r;
    try{r=request(action,body);}catch(Exception e){r=new Reply(503,"{\"error\":\"Hub unreachable. Check the PC and network.\"}");}
    final String script="window.receiveResult("+JSONObject.quote(id)+","+r.status+","+JSONObject.quote(r.body)+")";
    runOnUiThread(()->{if(web!=null)web.evaluateJavascript(script,null);});
   });
  }
  @JavascriptInterface public void reset(){runOnUiThread(()->{prefs.edit().clear().apply();token="";home("Disconnect the previous phone in Devices before pairing again.");});}
 }
 void editor(){
  web=new WebView(this);web.getSettings().setJavaScriptEnabled(true);web.getSettings().setDomStorageEnabled(true);web.getSettings().setAllowFileAccess(false);web.getSettings().setAllowContentAccess(false);
  web.addJavascriptInterface(new Bridge(),"Companion");
  web.setWebViewClient(new WebViewClient(){
   public boolean shouldOverrideUrlLoading(WebView w,WebResourceRequest r){return true;}
   public WebResourceResponse shouldInterceptRequest(WebView w,WebResourceRequest r){
    String path=r.getUrl().getPath();
    if("appassets.androidplatform.net".equals(r.getUrl().getHost())&&path.matches("/[a-zA-Z0-9_.-]*")){
     String f=path.equals("/")?"index.html":path.substring(1);
     String type=f.endsWith(".js")?"text/javascript":f.endsWith(".css")?"text/css":f.endsWith(".svg")?"image/svg+xml":f.endsWith(".png")?"image/png":f.endsWith(".woff2")?"font/woff2":"text/html";
     try{return new WebResourceResponse(type,"UTF-8",getAssets().open(f));}catch(Exception ignored){}
    }
    return new WebResourceResponse("text/plain","UTF-8",null);
   }
  });
  display(web);web.loadUrl("https://appassets.androidplatform.net/");
 }
}
