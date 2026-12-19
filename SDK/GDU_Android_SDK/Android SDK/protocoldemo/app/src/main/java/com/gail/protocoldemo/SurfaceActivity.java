package com.gail.protocoldemo;

import android.support.v7.app.AppCompatActivity;
import android.os.Bundle;

import com.guide.guidelibrary.GLSurfaceViewFragment;

public class SurfaceActivity extends AppCompatActivity {

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        setContentView(R.layout.activity_surface);
        getFragmentManager().beginTransaction().add(R.id.my_gl_surfaceview_container, new GLSurfaceViewFragment()).commit();
    }
}
