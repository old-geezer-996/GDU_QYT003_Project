package com.guide.guidelibrary;

import android.app.Fragment;
import android.content.Context;
import android.graphics.PixelFormat;
import android.opengl.GLSurfaceView;
import android.os.Bundle;
import android.util.DisplayMetrics;
import android.view.LayoutInflater;
import android.view.Surface;
import android.view.SurfaceHolder;
import android.view.View;
import android.view.ViewGroup;

import com.gail.protocoldemo.R;


public class GLSurfaceViewFragment extends Fragment{

    GLSurfaceView myGLSurfaceView;
    View layoutView;
    MyRender render;
    // 灰色背景图片
    public View mBackgroundView;
    public GLSurfaceViewFragment() {
        // Required empty public constructor
    }


    @Override
    public void onCreate(Bundle savedInstanceState) {

        super.onCreate(savedInstanceState);

    }

    @Override
    public View onCreateView(LayoutInflater inflater, ViewGroup container,
                             Bundle savedInstanceState) {
        // Inflate the layout for this fragment
        layoutView = inflater.inflate(R.layout.fragment_glsurface_view, container, false);

        myGLSurfaceView = (GLSurfaceView) layoutView.findViewById(R.id.my_gl_surfaceview);
        render = new MyRender(myGLSurfaceView);

        DisplayMetrics display = getResources().getDisplayMetrics();
        int mScreenWidth = display.widthPixels;
        int mScreenHeight = display.heightPixels;
        render.setShowRect(mScreenWidth, mScreenHeight);  //设置屏幕宽度，可根据视频宽高和屏幕宽高做一个等比例拉伸
        Realvideo.getInstance().setmRender(render);
        myGLSurfaceView.setRenderer(render);
        myGLSurfaceView.getHolder().setFixedSize(1280, 720); //设置此项可减少画面抖动
        myGLSurfaceView.getHolder().setFormat(PixelFormat.RGB_565);
        myGLSurfaceView.getHolder().addCallback(callback);
        myGLSurfaceView.setRenderMode(GLSurfaceView.RENDERMODE_WHEN_DIRTY); //设置此项后，执行requestRender则会更新显示
        return layoutView;
    }

    @Override
    public void onStart() {

        super.onStart();
    }

    @Override
    public void onAttach(Context context) {
        super.onAttach(context);

    }

    @Override
    public void onDestroy() {
        super.onDestroy();
        myGLSurfaceView.getHolder().getSurface().release();
        render = null;
    }
    //显示视频页面
    public void showVideo()
    {
        myGLSurfaceView.setVisibility(View.VISIBLE);
    }

    public void restartSurface() {
        callback.surfaceCreated(myGLSurfaceView.getHolder());
        System.out.println("-------------restartSurface---------------");
    }

    private SurfaceHolder.Callback callback = new SurfaceHolder.Callback() {

        @Override
        public void surfaceCreated(SurfaceHolder holder) {
            // TODO Auto-generated method stub
            Surface surface = holder.getSurface();

            // 必须严格按此顺序加载  此处重新加载是因为有时候pause掉应用时，再回来，加载的so文件会被系统回收
            System.loadLibrary("avutil-54");
            System.loadLibrary("swresample-1");
            System.loadLibrary("avcodec-56");
            System.loadLibrary("avformat-56");
            System.loadLibrary("swscale-3");
            System.loadLibrary("GuideStream");

            if (surface != null) {
                // 新建一个线程是因为openStream太耗时，导致进入主界面非常慢
                new Thread() {
                    @Override
                    public void run() {
                        super.run();
                            Realvideo.getInstance().OpenStream("rtsp://192.168.11.10/0", 0);

                    }
                }.start();
            }
        }

        @Override
        public void surfaceChanged(SurfaceHolder holder, int format, int width,
                                   int height) {
            // TODO Auto-generated method stub

        }

        @Override
        public void surfaceDestroyed(SurfaceHolder holder) {
            // TODO Auto-generated method stub

        }
    };

    @Override
    public void onDetach() {
        myGLSurfaceView.getHolder().getSurface().release();
        super.onDetach();
    }
}
