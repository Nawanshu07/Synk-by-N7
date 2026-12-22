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
 WebView web, welcome;
 volatile String pairedCode="";
 boolean pairing;
 SshTerminal terminal;
 ExecutorService pool=Executors.newFixedThreadPool(3);
 volatile String ip,pin,token;
 volatile boolean foreground;
 boolean scanning;
 int dp(int n){return Math.round(n*getResources().getDisplayMetrics().density);}
 protected void onCreate(Bundle b){
  super.onCreate(b);
  prefs=getSharedPreferences("hub",MODE_PRIVATE);
  ip=prefs.getString("ip","");pin=prefs.getString("pin","");token=prefs.getString("token","");
  getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR | View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR);
  getWindow().setStatusBarColor(0xfffffcf8);
  getWindow().setNavigationBarColor(0xfffffcf8);
  if(token.isEmpty())home("");else editor();
 }
 FrameLayout frame;
 void themeBars(boolean dark){
  runOnUiThread(()->{
   int color=dark?0xff171619:0xfffffcf8;
   View decor=getWindow().getDecorView();
   int flags=View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR | View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR;
   decor.setSystemUiVisibility(dark ? decor.getSystemUiVisibility() & ~flags : decor.getSystemUiVisibility() | flags);
   getWindow().setStatusBarColor(color);
   getWindow().setNavigationBarColor(color);
   if(frame!=null)frame.setBackgroundColor(color);
  });
 }
 void display(View view){
  frame=new FrameLayout(this);frame.setBackgroundColor(0xfffffcf8);
  frame.setOnApplyWindowInsetsListener((v,i)->{v.setPadding(i.getSystemWindowInsetLeft(),i.getSystemWindowInsetTop(),i.getSystemWindowInsetRight(),i.getSystemWindowInsetBottom());return i;});
  frame.addView(view);setContentView(frame);
 }
 void restoreWelcome(){
  ViewGroup parent=(ViewGroup)welcome.getParent();
  if(parent!=null && welcome.isAttachedToWindow())return;
  if(parent!=null)parent.removeView(welcome);
  display(welcome);
 }
 void home(String error){
  stopCamera();
  pairing=false;
  if(terminal!=null){terminal.dispose();terminal=null;}
  if(web!=null){
   if(web.getParent()!=null)((ViewGroup)web.getParent()).removeView(web);
   web.destroy();web=null;
  }
  if(isFinishing()||isDestroyed())return;
  if(welcome!=null){
   restoreWelcome();
   welcome.evaluateJavascript("window.pairProgress?.("+JSONObject.quote(error)+")",null);
   return;
  }
  welcome=localView();
  welcome.addJavascriptInterface(new PairBridge(error),"Pairing");
  openScreen(welcome);
 }
 public class PairBridge {
  @JavascriptInterface public void appearance(boolean dark){themeBars(dark);}
  final String error;
  PairBridge(String s){error=s;}
  @JavascriptInterface public String message(){return error;}
  @JavascriptInterface public void leave(){runOnUiThread(()->{if(welcome!=null && !pairing)finish();});}
  @JavascriptInterface public void scan(){runOnUiThread(()->{
   if(welcome==null || scanning || pairing || !foreground)return;
   if(checkSelfPermission(Manifest.permission.CAMERA)!=0)requestPermissions(new String[]{Manifest.permission.CAMERA},1);
   else Main.this.scan();
  });}
  @JavascriptInterface public void photo(){runOnUiThread(()->{
   if(welcome!=null && !pairing && foreground)choosePhoto();
  });}
  @JavascriptInterface public void connect(String link){runOnUiThread(()->{
   if(welcome!=null && !scanning && foreground && link!=null)pair(link);
  });}
 }
 public void onRequestPermissionsResult(int code,String[] p,int[] r){
  if(code==72 || code==73){if(web!=null)PhoneEvents.sync(this);return;}
  if(r.length>0&&r[0]==0)scan();else home("Camera unavailable. Choose a QR image or paste your link.");
 }
 protected void onResume(){super.onResume();foreground=true;if(web!=null)PhoneEvents.sync(this);}
 void stopCamera(){
  scanning=false;
  Camera c=camera;
  camera=null;
  if(c!=null){
   try{c.setPreviewCallback(null);c.stopPreview();}catch(RuntimeException ignored){}
   c.release();
  }
 }
 protected void onPause(){foreground=false;super.onPause();if(scanning)home("");}
 public void onBackPressed(){if(scanning)home("");else if(welcome!=null)welcome.evaluateJavascript("window.pairBack?.()",null);else if(web!=null)web.evaluateJavascript("document.querySelector('dialog[open] button[aria-label=Close],.phone-page button[aria-label=Close],.back-flows')?.click()",null);else super.onBackPressed();}
 protected void onStop(){
  if(terminal!=null)terminal.close();
  if(web!=null)web.evaluateJavascript("window.synkStopCMD?.()",null);
  super.onStop();
 }
 protected void onDestroy(){if(terminal!=null)terminal.dispose();stopCamera();pool.shutdownNow();super.onDestroy();}
 void choosePhoto(){
  try{
   startActivityForResult(new Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("image/*"),84);
  }catch(ActivityNotFoundException e){home("Image picker unavailable. Paste a pairing link instead.");}
 }
 protected void onActivityResult(int code,int result,Intent data){
  super.onActivityResult(code,result,data);
  if(code!=84 || result!=RESULT_OK || data==null || data.getData()==null || welcome==null)return;
  pairing=true;
  welcome.evaluateJavascript("window.pairProgress?.(null)",null);
  pool.execute(()->{
   String value;
   try{value=PairReader.photo(getContentResolver(),data.getData());}catch(Exception failure){value=null;}
   final String link=value;
   runOnUiThread(()->{
    pairing=false;
    if(link!=null)pair(link);else home("No QR found. Try a clearer image or use the pairing link.");
   });
  });
 }
 void focus(Camera c){
  if(camera!=c || c==null)return;
  try{
   c.cancelAutoFocus();
   c.autoFocus((ok,current)->{
    if(camera==current)try{current.cancelAutoFocus();}catch(RuntimeException ignored){}
   });
  }catch(RuntimeException ignored){}
 }
 void scan(){
  SurfaceView v=new SurfaceView(this);scanning=true;
  v.getHolder().addCallback(new SurfaceHolder.Callback(){
   public void surfaceChanged(SurfaceHolder h,int f,int w,int d){}
   public void surfaceDestroyed(SurfaceHolder h){stopCamera();}
   public void surfaceCreated(SurfaceHolder h){
    try{
     if(!scanning)return;
     Camera.CameraInfo info=new Camera.CameraInfo();
     int lens=0;
     for(int i=0;i<Camera.getNumberOfCameras();i++){
      Camera.getCameraInfo(i,info);
      if(info.facing==Camera.CameraInfo.CAMERA_FACING_BACK){lens=i;break;}
     }
     Camera.getCameraInfo(lens,info);
     camera=Camera.open(lens);
     camera.setDisplayOrientation(info.orientation);
     Camera.Parameters p=camera.getParameters();
     Camera.Size best=null;
     for(Camera.Size size:p.getSupportedPreviewSizes()){
      if(size.width<=1600 && size.height<=1080 &&
        (best==null || size.width*size.height>best.width*best.height))best=size;
     }
     if(best!=null)p.setPreviewSize(best.width,best.height);
     if(p.getSupportedPreviewFormats().contains(android.graphics.ImageFormat.NV21))
      p.setPreviewFormat(android.graphics.ImageFormat.NV21);
     if(p.getSupportedFocusModes()!=null)for(String mode:new String[]{"continuous-picture","continuous-video","auto"}){
      if(p.getSupportedFocusModes().contains(mode)){p.setFocusMode(mode);break;}
     }
     try{camera.setParameters(p);}catch(RuntimeException ignored){}
     Camera.Parameters actual=camera.getParameters();
     Camera.Size preview=actual.getPreviewSize();
     boolean portrait=info.orientation%180!=0;
     int width=portrait?preview.height:preview.width,height=portrait?preview.width:preview.height;
     float scale=Math.max(v.getWidth()/(float)width,v.getHeight()/(float)height);
     v.setLayoutParams(new FrameLayout.LayoutParams(Math.round(scale*width),Math.round(scale*height),Gravity.CENTER));
     camera.setPreviewDisplay(h);camera.startPreview();
     Camera active=camera;
     active.setErrorCallback((err,c)->{if(camera==c)home("Camera stopped. Reopen the scanner or choose a QR image.");});
     if("auto".equals(actual.getFocusMode()))focus(active);
     active.setOneShotPreviewCallback(Main.this::decode);
    }catch(Exception e){home("Camera unavailable. Choose a QR image or paste your link.");}
   }
  });
  FrameLayout view=new FrameLayout(this);
  view.addView(v);
  ScanGuide guide=new ScanGuide(this);
  guide.setOnClickListener(button->focus(camera));
  view.addView(guide);
  Button back=new Button(this);
  back.setText("Cancel");back.setAllCaps(false);back.setTextColor(Color.WHITE);
  android.graphics.drawable.GradientDrawable bg=new android.graphics.drawable.GradientDrawable();
  bg.setColor(0xee33333e);bg.setCornerRadius(dp(24));back.setBackground(bg);
  FrameLayout.LayoutParams pos=new FrameLayout.LayoutParams(dp(128),dp(48),Gravity.BOTTOM|Gravity.CENTER_HORIZONTAL);
  pos.bottomMargin=dp(34);view.addView(back,pos);
  back.setOnClickListener(button->home(""));
  Button photo=new Button(this);
  photo.setText("Open QR image");photo.setAllCaps(false);photo.setTextColor(Color.WHITE);
  photo.setBackgroundColor(Color.TRANSPARENT);
  FrameLayout.LayoutParams pick=new FrameLayout.LayoutParams(dp(166),dp(46),Gravity.BOTTOM|Gravity.CENTER_HORIZONTAL);
  pick.bottomMargin=dp(86);view.addView(photo,pick);
  photo.setOnClickListener(button->{home("");choosePhoto();});
  display(view);
 }
 void decode(byte[] bytes,Camera c){
  if(camera!=c)return;
  Camera.Size size;
  try{size=c.getParameters().getPreviewSize();}catch(RuntimeException error){home("Camera stopped. Try again.");return;}
  pool.execute(()->{
   String found;
   try{found=PairReader.frame(bytes,size.width,size.height);}catch(RuntimeException missed){found=null;}
   final String link=found;
   runOnUiThread(()->{
    if(camera!=c || !scanning)return;
    if(link!=null){pair(link);return;}
    getWindow().getDecorView().postDelayed(()->{
     if(camera==c && scanning)try{c.setOneShotPreviewCallback(this::decode);}
     catch(RuntimeException e){home("Camera stopped. Try again.");}
    },80);
   });
  });
 }
 void pair(String link){
  if(pairing || welcome==null || isDestroyed())return;
  stopCamera();
  pairing=true;
  String[] a=link.split("[|]");
  String part="[a-zA-Z0-9_-]{43}";
  boolean remote=a.length==4 && a[0].equals("SYN2") && a[1].matches(part) && a[2].matches(part);
  boolean local=a.length==4 && a[0].equals("AUT1") && a[1].matches("[0-9.]{7,15}") && a[2].matches("[a-f0-9]{64}");
  if((!remote && !local)||!a[3].matches(part)){home("Use the Android QR from Devices.");return;}
  ip=remote?"relay:"+a[1]:a[1];pin=a[2];token="";
  restoreWelcome();
  welcome.evaluateJavascript("window.pairProgress?.(null)",null);
  pool.execute(()->{
   try{
    String key=PhoneKey.create();
    JSONObject data=new JSONObject(request("pair",new JSONObject().put("code",a[3]).put("cmdKey",key).toString()).body);
    if(data.has("error")){runOnUiThread(()->home(data.optString("error")));return;}
    token=data.getString("token");
    prefs.edit().putString("token",token).putString("ip",ip).putString("pin",pin).apply();
    String code=PhoneKey.code(key);
    runOnUiThread(()->{
     if(isDestroyed() || isFinishing())return;
     pairedCode=data.optBoolean("cmd")?code:"";
     editor();
    });
   }catch(Exception e){runOnUiThread(()->home(remote?"Check both devices are online and their clocks are correct. Wait for the Internet QR and try again.":"Could not connect. Check the network and PC firewall, then create a fresh QR."));}
  });
 }
 static class Reply{int status;String body;Reply(int s,String b){status=s;body=b;}}
 Reply request(String action,String data)throws Exception{
  return request(ip,pin,token,action,data);
 }
 static Reply request(String ip,String pin,String token,String action,String data)throws Exception{
  if(ip.startsWith("relay:"))return SynkRelay.request(ip.substring(6),pin,token,action,data);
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
  @JavascriptInterface public void appearance(boolean dark){themeBars(dark);}
  @JavascriptInterface public String pairCode(){String code=pairedCode;pairedCode="";return code;}
  @JavascriptInterface public String events(){return PhoneEvents.status(Main.this,false);}
  @JavascriptInterface public String wifiName(){return PhoneEvents.wifi(Main.this);}
  @JavascriptInterface public void pauseEvents(){runOnUiThread(()->PhoneEvents.pauseAll(Main.this));}
  @JavascriptInterface public void wifiPermission(){runOnUiThread(()->requestPermissions(new String[]{Manifest.permission.ACCESS_COARSE_LOCATION,Manifest.permission.ACCESS_FINE_LOCATION},72));}
  @JavascriptInterface public boolean saveEvents(String json){
   if(json==null || json.length()>32000 || token.isEmpty() || !PhoneEvents.valid(json))return false;
   prefs.edit().putString("events",json).apply();
   runOnUiThread(()->{
    if(web==null || token.isEmpty())return;
    PhoneEvents.sync(Main.this);
    if(Build.VERSION.SDK_INT>=33 && !prefs.getBoolean("askedNotes",false) && !json.equals("[]")){
     prefs.edit().putBoolean("askedNotes",true).apply();
     requestPermissions(new String[]{Manifest.permission.POST_NOTIFICATIONS},73);
    }
   });
   return true;
  }
  @JavascriptInterface public String signCMD(String challenge){
   if(isFinishing() || !hasWindowFocus() || getSystemService(KeyguardManager.class).isDeviceLocked())return "";
   return PhoneKey.sign(challenge);
  }
  @JavascriptInterface public void post(String id,String action,String body){
   if(!action.matches("[a-z]+"))return;
   final String session=token;
   final WebView origin=web;
   pool.execute(()->{
    if(!session.equals(token))return;
    Reply r;
    // The WebView may still have queued polls after Android backgrounds the app.
    // User-enabled event rules go through PhoneEvents separately.
    if(!foreground && action.equals("state"))r=new Reply(200,"{\"unchanged\":true}");
    else try{r=request(ip,pin,session,action,body);}catch(Exception e){r=new Reply(503,"{\"error\":\"Hub unreachable. Check the PC and network.\"}");}
    if(action.equals("unpair") && r.status==200)runOnUiThread(()->{
     if(!session.equals(token))return;
     if(terminal!=null)terminal.close();TerminalLogin.forget(prefs);PhoneEvents.clear(Main.this);
    });
    final String script="window.receiveResult("+JSONObject.quote(id)+","+r.status+","+JSONObject.quote(r.body)+")";
    runOnUiThread(()->{if(web!=null && web==origin && session.equals(token))web.evaluateJavascript(script,null);});
   });
  }
  @JavascriptInterface public void reset(){runOnUiThread(()->{token="";PhoneEvents.clear(Main.this);TerminalLogin.forget(prefs);prefs.edit().clear().apply();home("Disconnect the previous phone in Devices before pairing again.");});}
 }
 void openScreen(WebView screen){
  display(screen);
  FrameLayout host=(FrameLayout)screen.getParent();
  FrameLayout splash=new FrameLayout(this);
  splash.setBackgroundColor(0xfffffcf8);
  splash.setClickable(true);
  ImageView mark=new ImageView(this);
  mark.setImageResource(R.drawable.synk_word);
  mark.setContentDescription("Opening Synk");
  splash.addView(mark,new FrameLayout.LayoutParams(dp(116),dp(54),Gravity.CENTER));
  host.addView(splash);
  screen.setTag(splash);
  mark.setAlpha(.55f);
  mark.animate().alpha(1).setDuration(280).start();
  screen.loadUrl("https://appassets.androidplatform.net/");
 }
 WebView localView(){
  WebView web=new WebView(this);
  web.setBackgroundColor(0xfffffcf8);
  web.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO_EXCLUDE_DESCENDANTS);
  web.getSettings().setJavaScriptEnabled(true);web.getSettings().setDomStorageEnabled(true);web.getSettings().setAllowFileAccess(false);web.getSettings().setAllowContentAccess(false);
  web.setWebViewClient(new WebViewClient(){
   public void onPageFinished(WebView w,String url){
    View splash=(View)w.getTag();
    if(splash==null)return;
    w.setTag(null);
    w.postVisualStateCallback(1,new WebView.VisualStateCallback(){
     public void onComplete(long id){
      splash.animate().alpha(0).setDuration(165).withEndAction(()->{
       if(splash.getParent()!=null)((ViewGroup)splash.getParent()).removeView(splash);
      }).start();
     }
    });
   }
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
  return web;
 }
 void editor(){
  pairing=false;
  WebView old=welcome;
  welcome=null;
  web=localView();
  web.addJavascriptInterface(new Bridge(),"Companion");
  terminal=new SshTerminal(this,web);
  web.addJavascriptInterface(terminal,"SynkSSH");
  openScreen(web);
  if(old!=null)old.destroy();
 }
}
