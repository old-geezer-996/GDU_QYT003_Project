package com.gail.protocoldemo;

import android.os.Bundle;
import android.support.v7.app.AppCompatActivity;
import android.view.View;
import android.widget.Button;
import android.widget.CheckBox;
import android.widget.EditText;
import android.widget.TextView;

import com.gdu.protocol.CameraProtocolConfig;
import com.gdu.protocol.FlightConfig;
import com.gdu.protocol.SendProtocol;
import com.gdu.protocol.event.CalibrationEvent;
import com.gdu.protocol.event.ControlWayEvent;
import com.gdu.protocol.event.GimbalEvent;
import com.gdu.protocol.event.LocationEvent;
import com.gdu.protocol.event.PlanElecEvent;
import com.gdu.protocol.event.PlanRowPitchEvent;
import com.gdu.protocol.event.RCEvent;
import com.gdu.protocol.event.RecordingEvent;
import com.gdu.protocol.event.SatelliteEvent;
import com.gdu.protocol.event.SdFormatEvent;
import com.gdu.protocol.event.SettingEvent;
import com.gdu.protocol.event.StateEvent;
import com.gdu.protocol.event.UnLockEvent;

import org.greenrobot.eventbus.EventBus;
import org.greenrobot.eventbus.Subscribe;
import org.greenrobot.eventbus.ThreadMode;


public class SendReceiveTestActivity extends AppCompatActivity implements View.OnClickListener {

    private Button mGpsMode, mAttitude, mChinaHand, mAmericaHand, mJapanHand, mTakePhoto, mRecord, mEvSet, mWbSet, mFormatSd, mCalibrate, mParamGet;
    private EditText mReturnAltitude, mAltitudeLimit, mDistance;
    private CheckBox mDisAltLimit;
    private TextView mControlMode, mCalibrateState, mGimbalState, mLocation, mPlaneState, mPlaneElec, mConnectState, mRCElec, mRecordState, mSatelliteNum, mFormatState, mC1, mC2, mAltitude, mFlightMode, mUnlockState;

    private boolean isRecording = false;


    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        setContentView(R.layout.activity_send_receive_test);
        initView();
        EventBus.getDefault().register(this);
    }

    private void initView() {
        mGpsMode = (Button) findViewById(R.id.btn_mode_gps);
        mAttitude = (Button) findViewById(R.id.btn_mode_attitude);
        mChinaHand = (Button) findViewById(R.id.btn_china);
        mAmericaHand = (Button) findViewById(R.id.btn_america);
        mJapanHand = (Button) findViewById(R.id.btn_japan);
        mTakePhoto = (Button) findViewById(R.id.btn_photo);
        mRecord = (Button) findViewById(R.id.btn_video);
        mEvSet = (Button) findViewById(R.id.btn_ev);
        mWbSet = (Button) findViewById(R.id.btn_wb);
        mFormatSd = (Button) findViewById(R.id.btn_format);
        mCalibrate = (Button) findViewById(R.id.btn_calibrate);
        mParamGet = (Button) findViewById(R.id.btn_get_params);

        mGpsMode.setOnClickListener(this);
        mAttitude.setOnClickListener(this);
        mChinaHand.setOnClickListener(this);
        mAmericaHand.setOnClickListener(this);
        mJapanHand.setOnClickListener(this);
        mTakePhoto.setOnClickListener(this);
        mRecord.setOnClickListener(this);
        mEvSet.setOnClickListener(this);
        mWbSet.setOnClickListener(this);
        mFormatSd.setOnClickListener(this);
        mCalibrate.setOnClickListener(this);
        mParamGet.setOnClickListener(this);

        mReturnAltitude = (EditText) findViewById(R.id.edt_return_altitude);
        mAltitudeLimit = (EditText) findViewById(R.id.edt_altitude_limit);
        mDistance = (EditText) findViewById(R.id.edt_distance_limit);

        mDisAltLimit = (CheckBox) findViewById(R.id.cbx_limit_switch);

        mControlMode = (TextView) findViewById(R.id.tv_control_hand);
        mCalibrateState = (TextView) findViewById(R.id.tv_calibrate_state);
        mGimbalState = (TextView) findViewById(R.id.tv_gimbal_state);
        mPlaneElec = (TextView) findViewById(R.id.tv_plane_elec);
        mPlaneState = (TextView) findViewById(R.id.tv_plane);
        mConnectState = (TextView) findViewById(R.id.tv_rc_connect);
        mRCElec = (TextView) findViewById(R.id.tv_rc_power);
        mRecordState = (TextView) findViewById(R.id.tv_recording_state);
        mSatelliteNum = (TextView) findViewById(R.id.tv_satellite_num);
        mFormatState = (TextView) findViewById(R.id.tv_format_state);
        mC1 = (TextView) findViewById(R.id.tv_c1);
        mC2 = (TextView) findViewById(R.id.tv_c2);
        mLocation = (TextView) findViewById(R.id.tv_location);
        mAltitude = (TextView) findViewById(R.id.tv_altitude);
        mFlightMode = (TextView) findViewById(R.id.tv_flight_mode);
        mUnlockState = (TextView) findViewById(R.id.tv_unlock_state);


    }

    @Override
    public void onClick(View v) {
        switch (v.getId()) {
            case R.id.btn_mode_gps:
                SendProtocol.getInstance().getChangeFlightModeCommand(FlightConfig.GPS_MODE);
                break;
            case R.id.btn_mode_attitude:
                SendProtocol.getInstance().getChangeFlightModeCommand(FlightConfig.ATTITUDE_MODE);
                break;
            case R.id.btn_china:
                SendProtocol.getInstance().getRemoteControlHandCommand(FlightConfig.CHINA_HAND);
                break;
            case R.id.btn_america:
                SendProtocol.getInstance().getRemoteControlHandCommand(FlightConfig.AMERICA_HAND);
                break;
            case R.id.btn_japan:
                SendProtocol.getInstance().getRemoteControlHandCommand(FlightConfig.JAPAN_HAND);
                break;
            case R.id.btn_photo:
                SendProtocol.getInstance().getCameraSettingCommand(CameraProtocolConfig.CamearModel_Picture, CameraProtocolConfig.CameraSeeting_TakePhoto, CameraProtocolConfig.TakePhoto_Begin);
                break;
            case R.id.btn_video:
                if (!isRecording)
                    SendProtocol.getInstance().getCameraSettingCommand(CameraProtocolConfig.CamearModel_Video, CameraProtocolConfig.CameraSeeting_Record, CameraProtocolConfig.Record_ON);
                else
                    SendProtocol.getInstance().getCameraSettingCommand(CameraProtocolConfig.CamearModel_Video, CameraProtocolConfig.CameraSeeting_Record, CameraProtocolConfig.Record_OFF);
                break;
            case R.id.btn_ev:
                SendProtocol.getInstance().getCameraSettingCommand(CameraProtocolConfig.CamearModel_Picture, CameraProtocolConfig.CameraSetting_EV, 8);
                break;
            case R.id.btn_wb:
                SendProtocol.getInstance().getCameraSettingCommand(CameraProtocolConfig.CamearModel_Picture, CameraProtocolConfig.CameraSetting_EV, 1);
                break;
            case R.id.btn_format:
                SendProtocol.getInstance().getCameraSettingCommand(CameraProtocolConfig.CamearModel_Global, CameraProtocolConfig.SDCard_Format, CameraProtocolConfig.SDCard_Format_Begin);
                break;
            case R.id.btn_calibrate:
                SendProtocol.getInstance().getAdjustMagnetismOrParaCommand(FlightConfig.CALIBRATE);
                break;
            case R.id.btn_get_params:
                SendProtocol.getInstance().getAdjustMagnetismOrParaCommand(FlightConfig.PARAM_GET);
                break;
        }
    }

    @Override
    protected void onDestroy() {
        EventBus.getDefault().unregister(this);
        super.onDestroy();
    }

    @Subscribe(threadMode = ThreadMode.MAIN)
    public void onSatellite(SatelliteEvent event) {
        mSatelliteNum.setText("卫星：" + event.getSatellite());
    }

    @Subscribe(threadMode = ThreadMode.MAIN)
    public void onCalibration(CalibrationEvent event) {
        mCalibrateState.setText("校磁状态：" + event.getCalibrateState());
    }

    @Subscribe(threadMode = ThreadMode.MAIN)
    public void onGimbal(GimbalEvent event) {
        mGimbalState.setText("方位：" + event.getDirect() + "俯仰：" + event.getPitch());
    }

    @Subscribe(threadMode = ThreadMode.MAIN)
    public void onControl(ControlWayEvent event) {
        mControlMode.setText("控制手：" + event.getControlMode());
    }

    @Subscribe(threadMode = ThreadMode.MAIN)
    public void onLocation(LocationEvent event) {
        mLocation.setText("经度：" + event.getLatitude() + "纬度：" + event.getLongitude());
    }

    @Subscribe(threadMode = ThreadMode.MAIN)
    public void onPlanElec(PlanElecEvent event) {
        mPlaneElec.setText("飞机电量：" + event.getPlanElec());
    }

    @Subscribe(threadMode = ThreadMode.MAIN)
    public void onPlanRowPitch(PlanRowPitchEvent event) {
        mPlaneState.setText("方位：" + event.getDirect() + "俯仰：" + event.getPlanPitch() + "横滚：" + event.getPlanRow());
    }

    @Subscribe(threadMode = ThreadMode.MAIN)
    public void onRC(RCEvent event) {
        mConnectState.setText("连接状态：" + event.getConnectState());
        mRCElec.setText("遥控电量：" + event.getRemoteElec());
    }

    @Subscribe(threadMode = ThreadMode.MAIN)
    public void onRecordingState(RecordingEvent event) {
        isRecording = event.isRecording();
        mRecordState.setText("录像状态：" + event.isRecording());
    }

    @Subscribe(threadMode = ThreadMode.MAIN)
    public void onSDFormat(SdFormatEvent event) {
        mFormatState.setText("格式化状态：" + event.isSuccess());
    }

    @Subscribe(threadMode = ThreadMode.MAIN)
    public void onSetting(SettingEvent event) {
        mC1.setText("c1:" + event.getC1());
        mC2.setText("c2:" + event.getC2());
    }

    @Subscribe(threadMode = ThreadMode.MAIN)
    public void onState(StateEvent event)
    {
        mAltitude.setText("高度：" + event.getAltitude());
        mFlightMode.setText("飞行模式："+event.getFlightState());
    }

    @Subscribe(threadMode = ThreadMode.MAIN)
    public void onUnlock(UnLockEvent event)
    {
        mUnlockState.setText("解锁状态："+event.isUnlock());
    }


    private void sendOneTouchTakeOff()
    {
        SendProtocol.takeOff = 1;  //一键起飞
        SendProtocol.expandC1 = 0; //C1自定义功能
        SendProtocol.expandC2 = 1; //C2自定义功能
        SendProtocol.isGimbalReset = true;  //云台回中
        SendProtocol.isReturn = true; //一键返航

        SendProtocol.getInstance().getUavCurStateCommand();
    }

}
