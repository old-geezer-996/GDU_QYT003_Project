package com.guide.guidelibrary;

import android.graphics.Bitmap;
import android.graphics.Bitmap.Config;
import android.media.ExifInterface;
import android.os.Environment;
import android.util.Log;
import java.io.File;
import java.io.FileNotFoundException;
import java.io.FileOutputStream;
import java.io.IOException;
import java.nio.ByteBuffer;
import java.util.Random;


public class Realvideo {
    final String TAG = "VideoInterface";
    MyRender mRender;
    private int noDataCount;
    private int delayTime = 35;
    private final int min = 3;
    private final int max = 4;
    private final int max2 = 5;
    private final int delayMax = 50;
    private final int delayMin = 20;
    private boolean isDecoding = false;

    private static Realvideo mRealVideo;
    private static long lastOpenTime;

    public Realvideo(MyRender render) {
        mRender = render;
    }

    public Realvideo() {
        // 必须严格按此顺序加载
        System.loadLibrary("avutil-54");
        System.loadLibrary("swresample-1");
        System.loadLibrary("avcodec-56");
        System.loadLibrary("avformat-56");
        System.loadLibrary("swscale-3");
        System.loadLibrary("GuideStream");
    }

    public static synchronized Realvideo getInstance() {
        if (mRealVideo == null) {
            mRealVideo = new Realvideo();
        }
        return mRealVideo;
    }


    public void setmRender(MyRender render) {
        mRender = render;
        mRender.update(1280, 720);
    }

    private native int openStream(String uriPath, int paramCount,
                                  Realvideo object);

    private native int closeStream();

    private native int startScope(String uriPath, boolean audioOn);

    private native int endScope();

    private native int slapPicture(String slapFile);

    public int OpenStream(String uriPath, int paramCount) {
        if (System.currentTimeMillis() - lastOpenTime > 3000) {
            int i = openStream(uriPath, paramCount, this);
            lastOpenTime = System.currentTimeMillis();
            return i;
        }
        return -2;
    }

    public int OpenStream() {
        if (System.currentTimeMillis() - lastOpenTime > 3000) {
            int i = openStream("rtsp://192.168.11.10/0", 0, this);
            lastOpenTime = System.currentTimeMillis();
            return i;
        }
        return -2;
    }

    public int CloseStream() {
        lastOpenTime = 0;
//        if(UavStaticVar.isRecording)
        {
            //如果关闭流时正在录像，则先停止录像避免录像文件无法播放
            EndScope();
        }
        int i = closeStream();
        isDecoding = false;
        return i;
    }


    public int SlapPicture(String uriPath) {
        slapPicture(uriPath);
        return 1;
    }

    public int StartScope(String uriPath, boolean audioOn) {
        return startScope(uriPath, audioOn);
    }

    public int EndScope() {
        return endScope();
    }

    public int connectState = 0;


    //JNI中回调的函数，会将连接状态回传
    public void OnConnectionStateChanged(int connectOK, int videoWidth,
                                         int videoHeight) {
        if (connectOK > 0) {
            connectState = 1;
            Log.e(TAG, "connect OK+state=" + connectState);
            mRender.update(videoWidth, videoHeight);
        } else {
            connectState = -1;
            Log.e(TAG, "connect Error+state=" + connectState);
        }
    }

    //暂时未用，但不要删除，JNI中有调用，删除会出错
    public void OnParamArrived(byte[] param, int length) {

    }



    //JNI回调函数，会将YUV数据传过来进行渲染
    public boolean OnFrameDataArrived(int width, int height, byte[] yData,
                                      byte[] uData, byte[] vData) {

        boolean frameDataChanged = false;
        mRender.update(yData, uData, vData);
        return frameDataChanged;
    }

    //拍照的照片数据，以RGB数组传递
    public void OnSlapDataArrived(int width, int height, byte[] rgbData,
                                  int length) {
        Bitmap _image = Bitmap.createBitmap(width, height, Config.RGB_565);
        _image.copyPixelsFromBuffer(ByteBuffer.wrap(rgbData));
        String fileName = Environment.getExternalStorageDirectory()+File.separator+"test.jpg";
        File f = new File(fileName);
        FileOutputStream fOut = null;
        try {
            fOut = new FileOutputStream(f);
        } catch (FileNotFoundException e) {
            e.printStackTrace();
        }
        _image.compress(Bitmap.CompressFormat.JPEG, 100, fOut);
        try {
            fOut.flush();
        } catch (IOException e) {
            e.printStackTrace();
        }
        try {
            fOut.close();
        } catch (IOException e) {
            e.printStackTrace();
        }
    }
}
