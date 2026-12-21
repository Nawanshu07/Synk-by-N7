package com.nawanshu.automation;

import android.content.ContentResolver;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.net.Uri;
import com.google.zxing.*;
import com.google.zxing.common.GlobalHistogramBinarizer;
import com.google.zxing.common.HybridBinarizer;
import com.google.zxing.qrcode.QRCodeReader;
import java.io.InputStream;
import java.util.Collections;
import java.util.Map;

final class PairReader {
    private static final Map<DecodeHintType,Boolean> hints =
        Collections.singletonMap(DecodeHintType.TRY_HARDER, Boolean.TRUE);

    private static String decode(LuminanceSource source, boolean global) {
        try {
            Binarizer bin = global ? new GlobalHistogramBinarizer(source) : new HybridBinarizer(source);
            return new QRCodeReader().decode(new BinaryBitmap(bin), hints).getText().trim();
        } catch (ReaderException | IllegalArgumentException miss) { return null; }
    }
    static String frame(byte[] data, int w, int h) {
        if (data==null || data.length<w*h) return null;
        int side=Math.min(w,h);
        LuminanceSource source=new PlanarYUVLuminanceSource(data,w,h,0,0,w,h,false);
        // Prefer the square the user is aiming at. Retry the whole sensor if off center.
        String text=decode(source.crop((w-side)/2,(h-side)/2,side,side),false);
        if(text==null)text=decode(source,false);
        if(text==null)text=decode(source,true);
        return text;
    }
    static String photo(ContentResolver resolver, Uri uri) throws Exception {
        if(!"content".equals(uri.getScheme()))return null;
        BitmapFactory.Options opts=new BitmapFactory.Options();
        opts.inJustDecodeBounds=true;
        try(InputStream in=resolver.openInputStream(uri)){ BitmapFactory.decodeStream(in,null,opts); }
        int edge=Math.max(opts.outHeight,opts.outWidth);
        if(edge<=0 || edge>64000)return null;
        opts.inJustDecodeBounds=false;
        opts.inSampleSize=1;
        while(edge/opts.inSampleSize>2048)opts.inSampleSize*=2;
        Bitmap image;
        try(InputStream in=resolver.openInputStream(uri)){ image=BitmapFactory.decodeStream(in,null,opts); }
        if(image==null)return null;
        int w=image.getWidth(),h=image.getHeight();
        int[] pixels=new int[w*h];
        image.getPixels(pixels,0,w,0,0,w,h);
        image.recycle();
        RGBLuminanceSource source=new RGBLuminanceSource(w,h,pixels);
        String text=decode(source,false);
        return text==null?decode(source,true):text;
    }
}
