using System;
using System.Collections.Generic;
using System.Linq;

namespace Simcraft.Cas;

// Geometry only: no game input. All points must be in isotropic image coordinates.
public static class SmartMorphGeometry {
    public readonly record struct Point(double X,double Y);
    public sealed record Metric(string Name,string Feature,double Value);
    public sealed record Difference(string Name,string Feature,double Delta);
    public static IReadOnlyList<Metric> Measure(IReadOnlyList<Point> p) {
        if(p.Count < 468 || p.Any(v=>!double.IsFinite(v.X)||!double.IsFinite(v.Y)))
            throw new ArgumentException("A valid MediaPipe face mesh is required.");
        double D(int a,int b) { var x=p[a].X-p[b].X; var y=p[a].Y-p[b].Y; return Math.Sqrt(x*x+y*y); }
        double scale=D(33,263);
        if(scale<1e-8) throw new ArgumentException("Degenerate eye baseline.");
        // Use eye baseline as a roll-invariant coordinate frame.
        double ux=(p[263].X-p[33].X)/scale, uy=(p[263].Y-p[33].Y)/scale;
        double V(int a,int b)=>((p[b].Y-p[a].Y)*ux-(p[b].X-p[a].X)*uy)/scale;
        Metric M(string n,string f,int a,int b)=>new(n,f,D(a,b)/scale);
        return new Metric[] {
            M("left_eye_width","eyes",33,133),M("right_eye_width","eyes",362,263),
            M("left_eye_opening","eyes",159,145),M("right_eye_opening","eyes",386,374),
            M("inner_eye_spacing","eyes",133,362),
            new("left_eye_tilt","eyes",V(33,133)),new("right_eye_tilt","eyes",V(362,263)),
            M("left_brow_gap","eyebrows",105,159),M("right_brow_gap","eyebrows",334,386),
            M("nose_width","nose",98,327),M("nose_length","nose",168,2),
            M("bridge_width","nose",193,417),
            M("mouth_width","mouth_lips",61,291),M("upper_lip","mouth_lips",0,13),
            M("lower_lip","mouth_lips",14,17),M("mouth_opening","mouth_lips",13,14),
            M("cheek_width","cheeks",234,454),M("jaw_width","chin_jaw",172,397),
            M("chin_length","chin_jaw",17,152),M("face_height","face_shape",10,152),
            M("forehead_height","forehead",10,168)
        };
    }
    public static IReadOnlyList<Difference> Compare(IReadOnlyList<Metric> target,IReadOnlyList<Metric> current) {
        var map=current.ToDictionary(x=>x.Name);
        if(target.Count==0 || target.Count!=current.Count) throw new ArgumentException("Metric sets differ.");
        return target.Select(t=>{
            if(!map.TryGetValue(t.Name,out var c)||c.Feature!=t.Feature||!double.IsFinite(t.Value)||!double.IsFinite(c.Value))
                throw new ArgumentException("Incompatible metrics.");
            return new Difference(t.Name,t.Feature,t.Value-c.Value);
        }).ToArray();
    }
    public static double Error(IReadOnlyList<Difference> d) {
        if(d.Count==0) throw new ArgumentException("Empty comparison.");
        return Math.Sqrt(d.GroupBy(x=>x.Feature).Average(g=>g.Average(x=>x.Delta*x.Delta)));
    }
    public static bool Accept(IReadOnlyList<Difference> before,IReadOnlyList<Difference> after,ISet<string> locked,double tolerance=0.001) {
        if(!double.IsFinite(tolerance)||tolerance<0) throw new ArgumentException("Invalid tolerance.");
        var map=before.ToDictionary(x=>x.Name);
        if(before.Count!=after.Count||after.Any(x=>!map.ContainsKey(x.Name)||map[x.Name].Feature!=x.Feature||!double.IsFinite(x.Delta))) return false;
        if(after.Any(x=>locked.Contains(x.Feature)&&Math.Abs(x.Delta-map[x.Name].Delta)>tolerance)) return false;
        return Error(after)+tolerance<Error(before);
    }
}
