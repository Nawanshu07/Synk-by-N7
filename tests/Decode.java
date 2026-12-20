import com.google.zxing.*;
import com.google.zxing.common.HybridBinarizer;
import com.google.zxing.qrcode.QRCodeReader;
import java.awt.image.BufferedImage;
import javax.imageio.ImageIO;
class Decode {
 public static void main(String[] args)throws Exception{
  BufferedImage image=ImageIO.read(System.in);
  int w=image.getWidth(),h=image.getHeight();
  RGBLuminanceSource source=new RGBLuminanceSource(w,h,image.getRGB(0,0,w,h,null,0,w));
  System.out.print(new QRCodeReader().decode(new BinaryBitmap(new HybridBinarizer(source))).getText());
 }
}
