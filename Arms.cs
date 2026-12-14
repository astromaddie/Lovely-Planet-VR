using System.Collections.Generic;
using UnityEngine;

public sealed partial class FrameVR
{
    Arms arms;

    void DrawArms(Vector3 center, Quaternion basis)
    {
        if(arms==null || arms.owner!=gun)
        {
            if(arms!=null) Destroy(arms.mesh);
            arms=new Arms(gun);
        }
        arms.Draw(center,basis,head.rotation);
#if LP_TEST
        if(mode=="sweep") CheckSweep(center,basis);
#endif
    }

    // Both sleeves are in one MeshFilter. The left has an elbow baked
    // into it. Use the straight right sleeve twice in a private mesh.
    sealed class Arms
    {
        // Vertex ranges in sharedassets0, mesh 73 in the GOG build.
        const int First=193, End=362, Details=505;
        const int Steps=10;
        public readonly Gun owner;
        readonly Transform model, hands;
        public readonly Mesh mesh;
        readonly Vector3[] vertices, offsets;
        readonly int[] ring=new int[End-First];
        readonly Vector3[] centers=new Vector3[Steps+1];
        readonly Quaternion[] rotations=new Quaternion[Steps+1];
        readonly Quaternion[] orientation={Quaternion.identity,Quaternion.identity};
        readonly Vector3[] clearance=new Vector3[2];
        Quaternion yaw=Quaternion.identity;
        bool vertical, pastVertical;

        public Arms(Gun item)
        {
            owner=item;
            model=item.transform.Find("sunshineGun/arms");
            hands=item.transform.Find("sunshineGun/hands");
            if(!model || !hands) return;
            var filter=model.GetComponent<MeshFilter>();
            if(!filter || !filter.sharedMesh || filter.sharedMesh.vertexCount!=513) return;
            mesh=filter.mesh;
            mesh.MarkDynamic();
            vertices=mesh.vertices;
            offsets=new Vector3[ring.Length];
            // The centre vertices of the two caps give the original axis.
            var start=vertices[350];
            var axis=vertices[337]-start;
            var inverse=Quaternion.Inverse(Quaternion.LookRotation(axis));
            float step=axis.magnitude/Steps;
            for(int i=0;i<ring.Length;i++)
            {
                var v=inverse*(vertices[First+i]-start);
                ring[i]=Mathf.RoundToInt(v.z/step);
                offsets[i]=new Vector3(v.x,v.y,0);
            }
            // The last two quads belong to the gun. Leave them in place.
            var triangles=new List<int>();
            int[] original=mesh.triangles;
            for(int i=0;i<original.Length;i+=3)
            {
                int a=original[i];
                if(a<First || (a>=End && a<Details)) continue;
                for(int j=0;j<3;j++) triangles.Add(original[i+j]);
                if(a<End)
                    for(int j=0;j<3;j++) triangles.Add(original[i+j]-First);
            }
            System.Array.Clear(vertices,ring.Length,First-ring.Length);
            System.Array.Clear(vertices,End,Details-End);
            mesh.triangles=triangles.ToArray();
        }

        public void Draw(Vector3 center,Quaternion basis,Quaternion headPose)
        {
            if(!mesh) return;
            // Hold the heading while looking straight up or down. If we
            // pitch through vertical, the projected forward reverses.
            // Pick its continuous sign without using head roll.
            var forward=headPose*Vector3.forward;
            forward.y=0;
            if(forward.sqrMagnitude<.01f) vertical=true;
            else
            {
                if(vertical) pastVertical=Vector3.Dot(forward,yaw*Vector3.forward)<0;
                vertical=false;
                yaw=Quaternion.LookRotation(pastVertical ? -forward : forward);
            }
            var body=basis*yaw;
            var local=Quaternion.Inverse(model.rotation)*body;
            // Centres of the two mittens in the hands mesh. End inside
            // each mitten so the joint stays covered at any wrist angle.
            Stretch(0,new Vector3(-.139f,-.728f,-.062f),center,body,local);
            Stretch(1,new Vector3(.130f,-.061f,-.095f),center,body,local);
            mesh.vertices=vertices;
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
        }

        // Bow the middle away from the head only on a close reach. Keep
        // the offset perpendicular to the arm, even when it points right
        // through the eyes. Favour the front in that case.
        Vector3 Bend(int side,Vector3 shoulder,Vector3 axis,float length)
        {
            var closest=shoulder+axis*Mathf.Clamp(-Vector3.Dot(shoulder,axis),0,length);
            float gap=.17f-closest.magnitude;
            if(gap<=0)
            {
                clearance[side]=Vector3.zero;
                return Vector3.zero;
            }

            var away=closest+.035f*Vector3.forward;
            away-=axis*Vector3.Dot(away,axis);
            var prior=clearance[side];
            prior-=axis*Vector3.Dot(prior,axis);
            // Crossing the head centre can reverse the nearest side in
            // one frame. Turn the bow around the arm instead of flipping.
            if(prior.sqrMagnitude>.01f)
            {
                float angle=Mathf.Atan2(Vector3.Dot(Vector3.Cross(prior,away),axis),
                                        Vector3.Dot(prior,away))*Mathf.Rad2Deg;
                away=Quaternion.AngleAxis(Mathf.Clamp(angle,-7,7),axis)*prior;
            }
            else if(away.sqrMagnitude<1e-8f) away=Vector3.Cross(axis,Vector3.up);
            clearance[side]=away.normalized;
            return clearance[side]*(gap*1.32f);
        }

        void Stretch(int side,Vector3 grip,Vector3 center,Quaternion body,Quaternion local)
        {
            float sign=side==0 ? -1 : 1;
            var shoulder=new Vector3(sign*.21f,-.24f,-.06f);
            var wrist=hands.TransformPoint(grip);
            var delta=Quaternion.Inverse(body)*(wrist-center)-shoulder;
            int first=side*First;
            if(delta.sqrMagnitude<1e-6f)
            {
                var point=model.InverseTransformPoint(wrist);
                for(int i=0;i<ring.Length;i++) vertices[first+i]=point;
                return;
            }

            // Carry the previous cross section around the new axis.
            // A fixed world up would roll the sleeve over at vertical.
            float length=delta.magnitude;
            var axis=delta/length;
            var previous=orientation[side];
            var aligned=Quaternion.FromToRotation(previous*Vector3.forward,axis)*previous;
            var rotation=Quaternion.LookRotation(axis,aligned*Vector3.up);
            orientation[side]=rotation;
            var bend=Bend(side,shoulder,axis,length);
            bool straight=bend==Vector3.zero;
            var origin=model.InverseTransformPoint(center);
            for(int j=0;j<=Steps;j++)
            {
                float f=(float)j/Steps;
                centers[j]=origin+local*(shoulder+delta*f+bend*(4*f*(1-f)))/GunScale;
                rotations[j]=straight ? local*rotation :
                    local*Quaternion.FromToRotation(axis,delta+bend*(4-8*f))*rotation;
            }
            for(int i=0;i<ring.Length;i++)
            {
                int j=ring[i];
                vertices[first+i]=centers[j]+rotations[j]*offsets[i];
            }
        }
    }
}
