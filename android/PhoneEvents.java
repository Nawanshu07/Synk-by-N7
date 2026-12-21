package com.nawanshu.automation;

import android.Manifest;
import android.app.*;
import android.content.*;
import android.content.pm.*;
import android.location.LocationManager;
import android.net.*;
import android.net.wifi.*;
import android.os.*;
import java.util.concurrent.*;
import org.json.*;

public class PhoneEvents extends Service {
    static volatile boolean active;
    static volatile String last="";
    private final Handler main=new Handler(Looper.getMainLooper());
    private final ThreadPoolExecutor queue=new ThreadPoolExecutor(1,1,0L,TimeUnit.MILLISECONDS,new ArrayBlockingQueue<>(60));
    private static final long MAX_AGE_MS=30000;
    private Boolean plugged;
    private String ssid;
    private boolean watching;
    private ConnectivityManager manager;
    private static SharedPreferences prefs(Context c){return c.getSharedPreferences("hub",MODE_PRIVATE);}
    static JSONArray rules(Context c){
        try{return new JSONArray(prefs(c).getString("events","[]"));}catch(Exception e){return new JSONArray();}
    }
    static boolean permitted(Context c){
        return c.checkSelfPermission(Manifest.permission.ACCESS_FINE_LOCATION)==PackageManager.PERMISSION_GRANTED;
    }
    static boolean location(Context c){
        return Build.VERSION.SDK_INT<28 || c.getSystemService(LocationManager.class).isLocationEnabled();
    }
    static String wifi(Context c){
        if(!permitted(c)||!location(c))return null;
        try{
            WifiInfo info=c.getApplicationContext().getSystemService(WifiManager.class).getConnectionInfo();
            if(info==null || info.getNetworkId()==-1)return "";
            String name=info.getSSID();
            if(name==null || name.equals(WifiManager.UNKNOWN_SSID))return null;
            return name.startsWith("\"") && name.endsWith("\"") && name.length()>1 ? name.substring(1,name.length()-1):name;
        }catch(Exception ignored){return null;}
    }
    static String status(Context c,boolean readNetwork){
        try{return new JSONObject().put("rules",rules(c)).put("active",active).put("last",last)
            .put("permission",permitted(c)).put("location",location(c)).put("wifi",readNetwork?wifi(c):null).toString();}
        catch(Exception ignored){return "{\"rules\":[]}";}
    }
    static boolean valid(String json){
        try{
            JSONArray list=new JSONArray(json);
            if(list.length()>30)return false;
            for(int i=0;i<list.length();i++){
                JSONObject r=list.getJSONObject(i);
                String event=r.getString("event"),name=r.getString("ssid");
                if(!event.matches("plug|unplug|join|leave") || !r.getString("id").matches("[a-z0-9-]{1,48}"))return false;
                if(!r.getString("key").matches("[a-fA-F0-9]{64}") || !r.getString("flow").matches("[a-zA-Z0-9-]{1,64}"))return false;
                if((event.equals("join") || event.equals("leave"))!=!name.isEmpty() || name.length()>32)return false;
                r.getBoolean("enabled");r.getBoolean("desktop");r.getString("name");
            }
            return true;
        }catch(Exception invalid){return false;}
    }
    static void pauseAll(Context c){
        try{
            JSONArray list=rules(c);
            for(int i=0;i<list.length();i++)list.getJSONObject(i).put("enabled",false);
            prefs(c).edit().putString("events",list.toString()).apply();
            last="All phone triggers paused";
        }catch(JSONException ignored){}
        c.stopService(new Intent(c,PhoneEvents.class));
    }
    static void clear(Context c){
        prefs(c).edit().remove("events").apply();
        last="";
        c.stopService(new Intent(c,PhoneEvents.class));
    }
    static void sync(Context c){
        Intent intent=new Intent(c,PhoneEvents.class);
        JSONArray list=rules(c);
        for(int i=0;i<list.length();i++)if(list.optJSONObject(i).optBoolean("enabled")){
            try{c.startForegroundService(intent);}catch(Exception e){last="Reopen Synk to resume monitoring.";}
            return;
        }
        c.stopService(intent);
    }
    private final BroadcastReceiver power=new BroadcastReceiver(){
        public void onReceive(Context c,Intent i){
            boolean next=Intent.ACTION_POWER_CONNECTED.equals(i.getAction());
            if(plugged!=null && plugged!=next)fire(next?"plug":"unplug","");
            plugged=next;
        }
    };
    private final Runnable sample=()->{
        String next=wifi(this);
        if(next==null)return;
        if(ssid!=null && !ssid.equals(next)){
            if(!ssid.isEmpty())fire("leave",ssid);
            if(!next.isEmpty())fire("join",next);
        }
        ssid=next;
    };
    private final ConnectivityManager.NetworkCallback network=new ConnectivityManager.NetworkCallback(){
        private void changed(){main.removeCallbacks(sample);main.postDelayed(sample,1500);}
        public void onAvailable(Network n){changed();}
        public void onLost(Network n){changed();}
        public void onCapabilitiesChanged(Network n,NetworkCapabilities caps){changed();}
    };
    public IBinder onBind(Intent i){return null;}
    public int onStartCommand(Intent intent,int flags,int startId){
        if(intent!=null && "pause".equals(intent.getAction())){
            pauseAll(this);
            return START_NOT_STICKY;
        }
        JSONArray list=rules(this);
        boolean needsWifi=false;
        int count=0;
        for(int i=0;i<list.length();i++){
            JSONObject r=list.optJSONObject(i);
            if(!r.optBoolean("enabled"))continue;
            count++;
            if(!r.optString("ssid").isEmpty())needsWifi=true;
        }
        if(count==0){stopSelf();return START_NOT_STICKY;}
        boolean enableWifi=needsWifi && permitted(this) && location(this);
        NotificationManager notifications=getSystemService(NotificationManager.class);
        notifications.createNotificationChannel(new NotificationChannel("events","Phone triggers",NotificationManager.IMPORTANCE_LOW));
        PendingIntent open=PendingIntent.getActivity(this,0,new Intent(this,Main.class).addFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP),PendingIntent.FLAG_IMMUTABLE);
        PendingIntent pause=PendingIntent.getService(this,1,new Intent(this,PhoneEvents.class).setAction("pause"),PendingIntent.FLAG_IMMUTABLE);
        Notification note=new Notification.Builder(this,"events").setSmallIcon(android.R.drawable.ic_popup_sync)
            .setContentTitle("Synk phone triggers").setContentText(needsWifi&&!enableWifi?"Wi-Fi paused. Check location access.":"Watching for your selected phone events")
            .addAction(new Notification.Action.Builder((android.graphics.drawable.Icon)null,"Pause all",pause).build())
            .setContentIntent(open).setOngoing(true).build();
        int types=Build.VERSION.SDK_INT>=34?ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE:0;
        if(enableWifi && Build.VERSION.SDK_INT>=29)types|=ServiceInfo.FOREGROUND_SERVICE_TYPE_LOCATION;
        try{
            if(Build.VERSION.SDK_INT>=29)startForeground(42,note,types);else startForeground(42,note);
        }catch(Exception e){last="Could not start monitoring. Check Android permissions.";stopSelf();return START_NOT_STICKY;}
        if(!active){
            Intent battery=registerReceiver(null,new IntentFilter(Intent.ACTION_BATTERY_CHANGED));
            if(battery!=null)plugged=battery.getIntExtra(BatteryManager.EXTRA_PLUGGED,0)!=0;
            IntentFilter events=new IntentFilter(Intent.ACTION_POWER_CONNECTED);
            events.addAction(Intent.ACTION_POWER_DISCONNECTED);
            if(Build.VERSION.SDK_INT>=33)registerReceiver(power,events,Context.RECEIVER_NOT_EXPORTED);else registerReceiver(power,events);
            active=true;
        }
        if(watching!=enableWifi){
            if(enableWifi){
                manager=getSystemService(ConnectivityManager.class);
                ssid=wifi(this);
                manager.registerNetworkCallback(new NetworkRequest.Builder().addTransportType(NetworkCapabilities.TRANSPORT_WIFI).build(),network,main);
            }else{manager.unregisterNetworkCallback(network);main.removeCallbacks(sample);ssid=null;}
            watching=enableWifi;
        }
        return START_NOT_STICKY;
    }
    private void fire(String type,String name){
        JSONArray list=rules(this);
        for(int i=0;i<list.length();i++){
            JSONObject r=list.optJSONObject(i);
            if(r.optBoolean("enabled") && type.equals(r.optString("event")) && name.equals(r.optString("ssid"))){
                String token=prefs(this).getString("token","");
                long deadline=SystemClock.elapsedRealtime()+MAX_AGE_MS;
                try{queue.execute(()->dispatch(r,token,deadline));}
                catch(RejectedExecutionException full){last="Too many pending events. Skipped.";}
            }
        }
    }
    private boolean enabled(String id,String token){
        if(!active || token.isEmpty() || !token.equals(prefs(this).getString("token","")))return false;
        JSONArray list=rules(this);
        for(int i=0;i<list.length();i++){
            JSONObject r=list.optJSONObject(i);
            if(id.equals(r.optString("id")) && r.optBoolean("enabled"))return true;
        }
        return false;
    }
    private void dispatch(JSONObject rule,String token,long deadline){
        SharedPreferences p=prefs(this);
        String ip=p.getString("ip",""),pin=p.getString("pin",""),id=rule.optString("id");
        String title=rule.optString("name")+" · ";
        if(!enabled(id,token))return;
        last=title+"Connecting…";
        for(int attempt=0;attempt<5 && enabled(id,token);attempt++){
            try{
                if(attempt>0)Thread.sleep(2000);
                if(!enabled(id,token))return;
                if(SystemClock.elapsedRealtime()>=deadline)break;
                Main.Reply reply=Main.request(ip,pin,token,"state","{}");
                if(reply.status==401){main.post(()->{if(token.equals(p.getString("token","")))clear(this);});return;}
                if(reply.status!=200)continue;
                JSONObject state=new JSONObject(reply.body),request=new JSONObject();
                String key=rule.getString("key");
                boolean desktop=rule.getBoolean("desktop");
                if(desktop){
                    JSONArray items=state.getJSONArray("mobileFlows");
                    for(int n=0;n<items.length();n++){
                        JSONObject f=items.getJSONObject(n);
                        if(key.equals(f.optString("key")))request.put("id",f.getString("id"));
                    }
                    if(!request.has("id")){last=title+"PC workflow unavailable or changed";return;}
                    if(state.optJSONObject("mobileRun")!=null && state.getJSONObject("mobileRun").optBoolean("running"))continue;
                }else{
                    String flow=rule.getString("flow");
                    if(!key.equals(state.getJSONObject("eventKeys").optString(flow))){last=title+"Workflow changed. Set the trigger again.";return;}
                    request.put("flow",flow).put("rev",state.getInt("rev"));
                    JSONObject run=state.getJSONArray("runs").optJSONObject(0);
                    if(run!=null && "Running".equals(run.optString("status")))continue;
                }
                if(!enabled(id,token))return;
                if(SystemClock.elapsedRealtime()>=deadline)break;
                // Never repeat a start request after an ambiguous network error.
                try{
                    Main.Reply result=Main.request(ip,pin,token,desktop?"mobile":"run",request.toString());
                    if(result.status==429)continue;
                    last=title+(result.status==200?"Started":new JSONObject(result.body).optString("error","Could not start"));
                }catch(Exception e){last=title+"Start unconfirmed. Check Runs.";}
                return;
            }catch(InterruptedException e){return;}catch(Exception e){last=title+"Waiting for PC";}
        }
        if(enabled(id,token))last=title+"Skipped. PC unavailable or busy.";
    }
    public void onDestroy(){
        if(active)unregisterReceiver(power);
        active=false;
        if(watching)manager.unregisterNetworkCallback(network);
        main.removeCallbacksAndMessages(null);
        queue.shutdownNow();
        super.onDestroy();
    }
}
