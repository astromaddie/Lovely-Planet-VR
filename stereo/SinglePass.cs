using UnityEngine;
using System;
using System.Runtime.InteropServices;

public sealed partial class FrameVR
{
    RenderTexture wide=null;
#if LP_STEREO
    [StructLayout(LayoutKind.Sequential)]
    struct StereoLens
    {
        public Vector4 left,right,moveLeft,moveRight;
    }

    [DllImport("LPStereo", CallingConvention=C)]
    static extern int StereoBegin(ref StereoLens lens);
    [DllImport("LPStereo", CallingConvention=C)]
    static extern int StereoEnd();

    bool stopped;
    StereoLens lens;
    Matrix4x4 projection;

    // The centre camera's projection has zero lens shift. Convert its
    // homogeneous position into eye clip space, then pack into half the width.
    Vector4 ScaleBias(int i,Matrix4x4 p)
    {
        Matrix4x4 e=projections[i];
        return new Vector4(.5f*e.m00/p.m00,e.m11/p.m11,
                           .5f*((i==0?-1:1)-e.m02),e.m12);
    }
    Vector4 EyeOffset(int i,Vector3 center)
    {
        Vector3 delta=Quaternion.Inverse(eyes[0].rotation)*(eyes[i].position-center);
        return new Vector4(-.5f*projections[i].m00*delta.x,projections[i].m11*delta.y,i==0?-1:1,0);
    }

    bool DrawStereo(Vector3 anchor,Quaternion basis,int mask)
    {
        if(stopped || (!level && scene!="mainmenu")) return false;
        try
        {
            Vector3 midpoint=(eyes[0].position+eyes[1].position)*.5f;
            if(!wide)
            {
                // The shader only shifts parallel views. The ordinary
                // two-camera path supports other headsets too.
                Vector3 baseline=Quaternion.Inverse(eyes[0].rotation)*(eyes[1].position-eyes[0].position);
                if(Quaternion.Angle(eyes[0].rotation,eyes[1].rotation)>.1f || Mathf.Abs(baseline.z)>.0001f)
                    throw new Exception("Non-parallel views");
                // Include the outer edge of either eye all the way to the
                // near plane. Only Unity's culling uses this wider frustum.
                var a=projections[0];
                var b=projections[1];
                projection=a;
                projection.m02=projection.m12=0;
                projection.m00=1/(Mathf.Max((1+Mathf.Abs(a.m02))/a.m00,(1+Mathf.Abs(b.m02))/b.m00)
                                  +.5f*Mathf.Abs(baseline.x)/Near);
                projection.m11=1/(Mathf.Max((1+Mathf.Abs(a.m12))/a.m11,(1+Mathf.Abs(b.m12))/b.m11)
                                  +.5f*Mathf.Abs(baseline.y)/Near);
                wide=new RenderTexture(2*Size,Size,24,RenderTextureFormat.ARGB32);
                if(!wide.Create()) throw new Exception("Wide target unavailable");
                lens=new StereoLens {left=ScaleBias(0,projection),right=ScaleBias(1,projection),
                    moveLeft=EyeOffset(0,midpoint),moveRight=EyeOffset(1,midpoint)};
            }
            view.targetTexture=wide;
            view.transform.position=anchor+basis*midpoint;
            view.transform.rotation=basis*eyes[0].rotation;
            view.projectionMatrix=projection;
            view.clearFlags=source.clearFlags;
            view.cullingMask=mask;
            wide.DiscardContents();
            if(StereoBegin(ref lens)==0) throw new Exception("Device unavailable");
            int result=0;
            try
            {
                view.Render();
#if LP_TEST
                Benchmark(2,0,0);
#endif
                view.clearFlags=CameraClearFlags.Depth;
                view.cullingMask=Front;
                view.Render();
            }
            finally { result=StereoEnd(); }
            if(result<=0) throw new Exception("Stereo draws "+result);
            var ptr=wide.GetNativeTexturePtr();
            for(int i=0;i<2;i++)
            {
                if(ptr==bound[i]) continue;
                if(SetEye(i,ptr,.5f)==0) throw new Exception("Wide texture missing");
                bound[i]=ptr;
            }
            return true;
        }
        catch(Exception e)
        {
            stopped=true;
            Debug.LogWarning("Stereo fallback to separate cameras: "+e.Message);
            return false;
        }
    }
#else
    bool DrawStereo(Vector3 anchor,Quaternion basis,int mask) { return false; }
#endif
}
