package com.guide.guidelibrary;
import android.opengl.GLES20;
import android.opengl.GLSurfaceView;
import android.opengl.GLSurfaceView.Renderer;
import java.nio.Buffer;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.FloatBuffer;

import javax.microedition.khronos.egl.EGLConfig;
import javax.microedition.khronos.opengles.GL10;


public class MyRender implements Renderer
{
	private GLSurfaceView mTargetSurface;
  int mHeight = 0, mWidth = 0;
  ByteBuffer mUByteBuffer = null;
  ByteBuffer mVByteBuffer = null;
  ByteBuffer mYByteBuffer = null;
  FloatBuffer positionBuffer = null;
  private int mScreenWidth, mScreenHeight;
  private GLProgram prog = new GLProgram(0);
  final float[] positionBufferData;
  int positionSlot = 0;
  int programHandle = 0;
  int texRangeSlot = 0;
  int[] texture = new int[3];
  int[] textureSlot = new int[3];
  int vertexShader = 0;
  int yuvFragmentShader = 0;
  
  byte[] yuvData = null;
  
  final float[] textCoodBufferData;
  FloatBuffer textCoodBuffer = null;
  
  boolean bNeedSleep = true;

  public MyRender(GLSurfaceView paramGLSurfaceView)
  {
	float[] arrayOfFloat1 = new float[16];

	arrayOfFloat1[0] = 0.0F;
	arrayOfFloat1[1] = 0.0F;
	arrayOfFloat1[2] = 0.0F;
	arrayOfFloat1[3] = 1.0F;

	arrayOfFloat1[4] = 0.0F;
	arrayOfFloat1[5] = 1.0F;
	arrayOfFloat1[6] = 0.0F;
	arrayOfFloat1[7] = 1.0F;

	arrayOfFloat1[8] = 1.0F;
	arrayOfFloat1[9] = 0.0F;
	arrayOfFloat1[10] = 0.0F;
	arrayOfFloat1[11] = 1.0F;

	arrayOfFloat1[12] = 1.0F;
	arrayOfFloat1[13] = 1.0F;
	arrayOfFloat1[14] = 0.0F;
	arrayOfFloat1[15] = 1.0F;

    this.textCoodBufferData = arrayOfFloat1;
    float[] arrayOfFloat = new float[16];

    arrayOfFloat[0] = -1.0F;
    arrayOfFloat[1] = 1.0F;
    arrayOfFloat[2] = 0.0F;
    arrayOfFloat[3] = 1.0F;

    arrayOfFloat[4] = -1.0F;
    arrayOfFloat[5] = -1.0F;
    arrayOfFloat[6] = 0.0F;
    arrayOfFloat[7] = 1.0F;

    arrayOfFloat[8] = 1.0F;
    arrayOfFloat[9] = 1.0F;
    arrayOfFloat[10] = 0.0F;
    arrayOfFloat[11] = 1.0F;

    arrayOfFloat[12] = 1.0F;
    arrayOfFloat[13] = -1.0F;
    arrayOfFloat[14] = 0.0F;
    arrayOfFloat[15] = 1.0F;

    this.positionBufferData = arrayOfFloat;
    mTargetSurface=paramGLSurfaceView;
    paramGLSurfaceView.setEGLContextClientVersion(2);
  }

  //编译着色器代码
  public static int compileShader(String paramString, int paramInt)
  {
    int i = GLES20.glCreateShader(paramInt);
    if (i != 0)
    {
      int[] arrayOfInt = new int[1];
      GLES20.glShaderSource(i, paramString);
      GLES20.glCompileShader(i);
      GLES20.glGetShaderiv(i, 35713, arrayOfInt, 0);
      if (arrayOfInt[0] == 0)
      {
        GLES20.glDeleteShader(i);
        i = 0;
      }
    }
    return i;
  }

  //编写着色器代码，顶点着色器和片元着色器，片元着色器主要用于将YUV转换为RGB
  public long createShaders()
  {
	String fragmentShaderCode ="uniform sampler2D Ytex;\n";
	fragmentShaderCode += "uniform sampler2D Utex;\n" ;
	fragmentShaderCode += "uniform sampler2D Vtex;\n" ;		 
	fragmentShaderCode += "precision mediump float;  \n";
	fragmentShaderCode += "varying vec4 VaryingTexCoord0; \n" ;		
	fragmentShaderCode += "vec4 color;\n" ;		
	fragmentShaderCode += 	"void main()\n" ;
	fragmentShaderCode += "{\n" ;
	fragmentShaderCode += "float yuv0 = (texture2D(Ytex,VaryingTexCoord0.xy)).r;\n" ;
	fragmentShaderCode += "float yuv1 = (texture2D(Utex,VaryingTexCoord0.xy)).r;\n" ;
	fragmentShaderCode += "float yuv2 = (texture2D(Vtex,VaryingTexCoord0.xy)).r;\n" ;
	fragmentShaderCode += "\n" ;
	fragmentShaderCode += "color.r = yuv0 + 1.4022 * yuv2 - 0.7011;\n" ;
	fragmentShaderCode += "color.r = (color.r < 0.0) ? 0.0 : ((color.r > 1.0) ? 1.0 : color.r);\n" ;
	fragmentShaderCode += "color.g = yuv0 - 0.3456 * yuv1 - 0.7145 * yuv2 + 0.53005;\n" ;
	fragmentShaderCode += "color.g = (color.g < 0.0) ? 0.0 : ((color.g > 1.0) ? 1.0 : color.g);\n" ;
	fragmentShaderCode += "color.b = yuv0 + 1.771 * yuv1 - 0.8855;\n" ;
	fragmentShaderCode += "color.b = (color.b < 0.0) ? 0.0 : ((color.b > 1.0) ? 1.0 : color.b);\n" ;
	fragmentShaderCode += "gl_FragColor = color;\n" ;
	fragmentShaderCode += "}\n" ;
	
	String vertexShaderCode = "uniform mat4 uMVPMatrix;   \n";
	vertexShaderCode += "attribute vec4 vPosition;  \n";
	vertexShaderCode += "attribute vec4 myTexCoord; \n";
	vertexShaderCode += "varying vec4 VaryingTexCoord0; \n";
	vertexShaderCode += "void main(){               \n";
	vertexShaderCode += "VaryingTexCoord0 = myTexCoord; \n";
	vertexShaderCode += "gl_Position = vPosition; \n";
	vertexShaderCode += "}  \n";

	int[] arrayOfInt = new int[1];
	int i = compileShader(vertexShaderCode, 35633);
	this.vertexShader = i;
	
	int j = compileShader(fragmentShaderCode, 35632);
	this.yuvFragmentShader = j;
	this.programHandle = GLES20.glCreateProgram();
	GLES20.glAttachShader(this.programHandle, this.vertexShader);
	GLES20.glAttachShader(this.programHandle, this.yuvFragmentShader);
	GLES20.glLinkProgram(this.programHandle);
	GLES20.glGetProgramiv(this.programHandle, 35714, arrayOfInt, 0);

    if (arrayOfInt[0] == 0) destroyShaders();
	this.texRangeSlot = GLES20.glGetAttribLocation(this.programHandle, "myTexCoord");
	
	this.textureSlot[0] = GLES20.glGetUniformLocation(this.programHandle, "Ytex");
	this.textureSlot[1] = GLES20.glGetUniformLocation(this.programHandle, "Utex");
	this.textureSlot[2] = GLES20.glGetUniformLocation(this.programHandle, "Vtex");
	
	this.positionSlot = GLES20.glGetAttribLocation(this.programHandle, "vPosition");
    return 0;
  }

  public long destroyShaders()
  {
    if (this.programHandle != 0)
    {
      GLES20.glDetachShader(this.programHandle, this.yuvFragmentShader);
      GLES20.glDetachShader(this.programHandle, this.vertexShader);
      GLES20.glDeleteProgram(this.programHandle);
      this.programHandle = 0;
    }
    if (this.yuvFragmentShader != 0)
    {
      GLES20.glDeleteShader(this.yuvFragmentShader);
      this.yuvFragmentShader = 0;
    }
    if (this.vertexShader != 0)
    {
      GLES20.glDeleteShader(this.vertexShader);
      this.vertexShader = 0;
    }
    return 0L;
  }

  public int loadTexture(int paramInt1, int paramInt2, int paramInt3, Buffer paramBuffer)
  {
    GLES20.glBindTexture(GLES20.GL_TEXTURE_2D, paramInt1);
    GLES20.glTexParameteri(GLES20.GL_TEXTURE_2D, GLES20.GL_TEXTURE_MIN_FILTER,GLES20.GL_LINEAR);
    GLES20.glTexParameteri(GLES20.GL_TEXTURE_2D, GLES20.GL_TEXTURE_MAG_FILTER, GLES20.GL_LINEAR);
    GLES20.glTexParameteri(GLES20.GL_TEXTURE_2D, GLES20.GL_TEXTURE_WRAP_S, GLES20.GL_CLAMP_TO_EDGE);
    GLES20.glTexParameteri(GLES20.GL_TEXTURE_2D, GLES20.GL_TEXTURE_WRAP_T, GLES20.GL_CLAMP_TO_EDGE);
    GLES20.glTexImage2D(GLES20.GL_TEXTURE_2D, 0, GLES20.GL_LUMINANCE, paramInt2, paramInt3, 0, GLES20.GL_LUMINANCE, GLES20.GL_UNSIGNED_BYTE, paramBuffer);
    return 0;
  }

  public int loadVBOs()
  {
	this.textCoodBuffer = ByteBuffer.allocateDirect(4 * this.textCoodBufferData.length).order(ByteOrder.nativeOrder()).asFloatBuffer();
	this.textCoodBuffer.put(this.textCoodBufferData).position(0);
		    
	this.positionBuffer = ByteBuffer.allocateDirect(4 * this.positionBufferData.length).order(ByteOrder.nativeOrder()).asFloatBuffer();
	this.positionBuffer.put(this.positionBufferData).position(0);
	
	return 0;
  }

  public void onDrawFrame(GL10 gl)
  {
	  GLES20.glClear(16384);
	  synchronized (this) {
		 if ((this.mWidth == 0) || (this.mHeight == 0) || (this.mYByteBuffer == null) || (this.mUByteBuffer == null) || (this.mVByteBuffer == null))
			 return;

        if(checkBufferNull())
        {
        }else {
          draw(this.mYByteBuffer, this.mUByteBuffer, this.mVByteBuffer, this.mWidth, this.mHeight, gl);
        }
	  }
  }
  public int draw(ByteBuffer paramByteBuffer1, ByteBuffer paramByteBuffer2, ByteBuffer paramByteBuffer3, int paramInt1, int paramInt2, GL10 gl)
  {
    GLES20.glClear(GLES20.GL_COLOR_BUFFER_BIT);
    GLES20.glClearColor(0.0F, 0.0F, 0.0F, 1.0F);
    GLES20.glUseProgram(this.programHandle);
    paramByteBuffer1.position(0);
    GLES20.glActiveTexture(GLES20.GL_TEXTURE0);
    loadTexture(this.texture[0], paramInt1, paramInt2, paramByteBuffer1);
    paramByteBuffer2.position(0);
    GLES20.glActiveTexture(GLES20.GL_TEXTURE1);
    loadTexture(this.texture[1], paramInt1 >> 1, paramInt2 >> 1, paramByteBuffer2);
    paramByteBuffer3.position(0);
    GLES20.glActiveTexture(GLES20.GL_TEXTURE2);
    loadTexture(this.texture[2], paramInt1 >> 1, paramInt2 >> 1, paramByteBuffer3);
    GLES20.glUniform1i(this.textureSlot[0], 0);
    GLES20.glUniform1i(this.textureSlot[1], 1);
    GLES20.glUniform1i(this.textureSlot[2], 2);
    
    this.positionBuffer.position(0);
    GLES20.glEnableVertexAttribArray(this.positionSlot);
    GLES20.glVertexAttribPointer(this.positionSlot, 4, GLES20.GL_FLOAT, false, 0, this.positionBuffer);
    this.textCoodBuffer.position(0);
    
    GLES20.glEnableVertexAttribArray(this.texRangeSlot);
    GLES20.glVertexAttribPointer(this.texRangeSlot, 4, GLES20.GL_FLOAT, false, 0, this.textCoodBuffer);

    GLES20.glDrawArrays(GLES20.GL_TRIANGLE_STRIP, 0, 4);
    GLES20.glDisableVertexAttribArray(this.positionSlot);
    
    GLES20.glDisableVertexAttribArray(this.texRangeSlot);
    return 0;
  }
  
  public void onSurfaceChanged(GL10 paramGL10, int paramInt1, int paramInt2)
  {
    GLES20.glViewport(0, 0, paramInt1, paramInt2);
  }

  public void onSurfaceCreated(GL10 paramGL10, EGLConfig paramEGLConfig)
  {
    GLES20.glClearColor(0.0F, 0.0F, 0.0F, 1.0F);
    GLES20.glGenTextures(3, this.texture, 0);
    createShaders();
    loadVBOs();
  }


  private boolean checkBufferNull() {
    int i;
    int n = mWidth * mHeight / 4;
    for (i = 0; i < n; i++) {
      if (mYByteBuffer.get(i) != 0) {
        return false;
      }
      i = i + 20000;
    }
    for (i = 0; i < n; i++) {
      if (mUByteBuffer.get(i) != 0) {
        return false;
      }
      i = i + 20000;
    }
    for (i = 0; i < n; i++) {
      if (mVByteBuffer.get(i) != 0) {
        return false;
      }
      i = i + 20000;
    }
    return true;
  }
  public int unloadVBOs()
  {
    if(this.positionBuffer != null) this.positionBuffer = null;
    return 0;
  }

  int writeSample(byte[] paramArrayOfByte, int width, int height)
  {
	synchronized (this) {
		if ((width == 0) || (height == 0)) return 0;
	      if((width != this.mWidth) || (height != this.mHeight))
	      {
	        this.mWidth = width;
	        this.mHeight = height;
	        this.mYByteBuffer = ByteBuffer.allocate(this.mWidth * this.mHeight);
	        this.mUByteBuffer = ByteBuffer.allocate(this.mWidth * this.mHeight / 4);
	        this.mVByteBuffer = ByteBuffer.allocate(this.mWidth * this.mHeight / 4);
	      }
	      
	      if(this.mYByteBuffer != null)
	      {
	        this.mYByteBuffer.position(0);
	        this.mYByteBuffer.put(paramArrayOfByte, 0, this.mWidth * this.mHeight);
	        this.mYByteBuffer.position(0);
	      }
	      
	      if(this.mUByteBuffer != null)
	      {
	        this.mUByteBuffer.position(0);
	        this.mUByteBuffer.put(paramArrayOfByte, this.mWidth * this.mHeight, this.mWidth * this.mHeight / 4);
	        this.mUByteBuffer.position(0);
	      }
	      
	      if(this.mVByteBuffer != null)
	      {
	    	  this.mVByteBuffer.position(0);
	          this.mVByteBuffer.put(paramArrayOfByte, 5 * (this.mWidth * this.mHeight) / 4, this.mWidth * this.mHeight / 4);
	          this.mVByteBuffer.position(0);
	      }
	      bNeedSleep = false;
	      return 1;
	  }
	}
  
  /**
   * this method will be called from native code, it happens when the video is about to play or
   * the video size changes.
   */
  public void setShowRect(int width, int height) {
  	  mScreenWidth = width;
      mScreenHeight = height;
	}
  
  public void update(int w, int h) {
      if (w > 0 && h > 0) {
          // 根据视频宽高和屏幕宽高进行等比例缩放
          if (mScreenWidth > 0 && mScreenHeight > 0) {
              float f1 = 1f * mScreenHeight / mScreenWidth;
              float f2 = 1f * h / w;
              if (f1 == f2) {
                  prog.createBuffers(GLProgram.squareVertices);
              } else if (f1 < f2) {
                  float widScale = f1 / f2;
                  prog.createBuffers(new float[] { -widScale, -1.0f, widScale, -1.0f, -widScale, 1.0f, widScale,
                          1.0f, });
              } else {
                  float heightScale = f2 / f1;
                  prog.createBuffers(new float[] { -1.0f, -heightScale, 1.0f, -heightScale, -1.0f, heightScale, 1.0f,
                          heightScale, });
              }
          }

          if (w != mWidth && h != mHeight) {
              this.mWidth = w;
              this.mHeight = h;
              int yarraySize = w * h;
              int uvarraySize = yarraySize / 4;
              synchronized (this) {
            	  mYByteBuffer = ByteBuffer.allocate(yarraySize);
                  mUByteBuffer = ByteBuffer.allocate(uvarraySize);
                  mVByteBuffer = ByteBuffer.allocate(uvarraySize);
              }
          }
      }
  }

  /**
   * this method will be called from native code, it's used for passing yuv data to me.
   */
  public void update(byte[] ydata, byte[] udata, byte[] vdata) {
	  try {
        synchronized (this) {
            mYByteBuffer.position(0);
          mYByteBuffer.put(ydata, 0, ydata.length);
            mYByteBuffer.position(0);
            mUByteBuffer.position(0);
          mUByteBuffer.put(udata, 0, udata.length);
            mUByteBuffer.position(0);
            mVByteBuffer.position(0);
          mVByteBuffer.put(vdata, 0, vdata.length);
            mVByteBuffer.position(0);
        }

        // request to render
        mTargetSurface.requestRender();
      }catch (NullPointerException e)
      {
      }
  }
}