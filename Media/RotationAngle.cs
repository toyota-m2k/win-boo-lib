using System;
using System.Collections.Generic;
using System.Text;
using Windows.Media.Effects;
using Windows.Media.MediaProperties;

namespace io.github.toyota32k.BooLib.Media; 
public enum RotationAngle {
    None = 0,
    Rotate90 = 90,
    Rotate180 = 180,
    Rotate270 = 270
}

public sealed class Rotation {
    public RotationAngle Angle { get; }

    private Rotation(RotationAngle angle) {
        Angle = angle;
    }

    public static Rotation RotateZero = new Rotation(RotationAngle.None);
    public static Rotation Rotate90 = new Rotation(RotationAngle.Rotate90);
    public static Rotation Rotate180 = new Rotation(RotationAngle.Rotate180);
    public static Rotation Rotate270 = new Rotation(RotationAngle.Rotate270);

    public static Rotation operator +(Rotation a) => a;
    public static Rotation operator -(Rotation a) => Rotation.RotateZero - a;
    public static Rotation operator + (Rotation a, Rotation b) {
        return (((int)a.Angle + (int)b.Angle) % 360) switch {
            90 => Rotate90,
            180 => Rotate180,
            270 => Rotate270,
            _ => RotateZero
        };
    }
    public static Rotation operator - (Rotation a, Rotation b) {
        return (((int)a.Angle - (int)b.Angle + 360) % 360) switch {
            90 => Rotate90,
            180 => Rotate180,
            270 => Rotate270,
            _ => RotateZero
        };
    }

    public static Rotation operator ++ (Rotation a) {
        return a + Rotation.Rotate90;
    }
    public static Rotation operator -- (Rotation a) {
        return a - Rotation.Rotate90;
    }

    public VideoTransformEffectDefinition GetTransform() {
        var x = Rotate90;
        x += Rotate90;
        var transform = new VideoTransformEffectDefinition();
        transform.Rotation = Angle switch {
            RotationAngle.Rotate90 => MediaRotation.Clockwise90Degrees,
            RotationAngle.Rotate180 => MediaRotation.Clockwise180Degrees,
            RotationAngle.Rotate270 => MediaRotation.Clockwise270Degrees,
            _ => MediaRotation.None
        };
        return transform;
    }
}