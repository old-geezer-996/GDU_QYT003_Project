package com.gail.protocoldemo;

import android.content.Intent;
import android.support.v7.app.AppCompatActivity;
import android.os.Bundle;
import android.view.View;
import android.widget.Button;

import com.gdu.protocol.ConnectThread;


public class MainActivity extends AppCompatActivity implements View.OnClickListener{

    private Button mReceiveTest;
    private Button mSendTest;
    private Button mConnect;

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        setContentView(R.layout.activity_main);
        mReceiveTest = (Button)findViewById(R.id.btn_receive_test);
        mSendTest = (Button)findViewById(R.id.btn_send_test);
        mConnect = (Button)findViewById(R.id.btn_connect_socket);

        mReceiveTest.setOnClickListener(this);
        mSendTest.setOnClickListener(this);
        mConnect.setOnClickListener(this);
    }

    @Override
    protected void onDestroy() {
        super.onDestroy();
    }

    @Override
    public void onClick(View v) {
        switch (v.getId())
        {
            case R.id.btn_connect_socket:
                ConnectThread.getInstance().startThread();
                ConnectThread.getInstance().setThreadStop();
                break;
            case R.id.btn_receive_test:
                startActivity(new Intent(MainActivity.this,SendReceiveTestActivity.class));
                break;
            case R.id.btn_send_test:
                startActivity(new Intent(MainActivity.this,SurfaceActivity.class));
                break;
        }
    }
}
