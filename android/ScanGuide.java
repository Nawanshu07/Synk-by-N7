package com.nawanshu.automation;

import android.animation.ValueAnimator;
import android.content.Context;
import android.graphics.*;
import android.view.View;
import android.view.animation.AccelerateDecelerateInterpolator;

final class ScanGuide extends View {
    private final Paint paint = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final RectF window = new RectF();
    private final Path mask = new Path();
    private final Path corners = new Path();
    private final float dp;
    private final ValueAnimator sweep = ValueAnimator.ofFloat(0,1);

    ScanGuide(Context context) {
        super(context);
        dp=getResources().getDisplayMetrics().density;
        setContentDescription("Scan the QR code shown on your PC");
        sweep.setDuration(1750);
        sweep.setRepeatMode(ValueAnimator.REVERSE);
        sweep.setRepeatCount(ValueAnimator.INFINITE);
        sweep.setInterpolator(new AccelerateDecelerateInterpolator());
        sweep.addUpdateListener(a->invalidate());
    }
    protected void onAttachedToWindow(){
        super.onAttachedToWindow();
        if(ValueAnimator.areAnimatorsEnabled())sweep.start();
    }
    protected void onDetachedFromWindow(){
        sweep.cancel();
        super.onDetachedFromWindow();
    }
    protected void onSizeChanged(int w,int h,int oldW,int oldH) {
        float side=Math.min(Math.min(w*.75f,h*.46f),330*dp);
        float l=(w-side)/2,t=(h-side)/2;
        window.set(l,t,l+side,t+side);
        mask.reset();
        mask.setFillType(Path.FillType.EVEN_ODD);
        mask.addRect(0,0,w,h,Path.Direction.CW);
        mask.addRoundRect(window,20*dp,20*dp,Path.Direction.CW);
        corners.reset();
        for(int x:new int[]{-1,1})for(int y:new int[]{-1,1}){
            float a=x==1?l:l+side,b=y==1?t:t+side;
            corners.moveTo(a+x*40*dp,b);
            corners.lineTo(a+x*20*dp,b);
            corners.quadTo(a,b,a,b+y*20*dp);
            corners.lineTo(a,b+y*40*dp);
        }
    }
    protected void onDraw(Canvas c){
        paint.setStyle(Paint.Style.FILL);
        paint.setColor(0xbb101017);
        c.drawPath(mask,paint);
        paint.setColor(Color.WHITE);
        paint.setTextAlign(Paint.Align.CENTER);
        paint.setTextSize(22*dp);
        paint.setTypeface(Typeface.create("sans-serif-medium",0));
        c.drawText("Scan QR code",window.centerX(),window.top-56*dp,paint);
        paint.setTextSize(14*dp);
        paint.setTypeface(Typeface.DEFAULT);
        c.drawText("Center the code and tap to focus",window.centerX(),window.top-27*dp,paint);
        paint.setStyle(Paint.Style.STROKE);
        paint.setStrokeWidth(4*dp);
        paint.setStrokeCap(Paint.Cap.ROUND);
        paint.setColor(0xffff855e);
        c.drawPath(corners,paint);
        if(sweep.isRunning()){
            float y=window.top+18*dp+(window.height()-36*dp)*sweep.getAnimatedFraction();
            paint.setStrokeWidth(2*dp);
            c.drawLine(window.left+12*dp,y,window.right-12*dp,y,paint);
        }
    }
}
