using FFMpegCore.Enums;
using Microsoft.UI.Xaml;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace io.github.toyota32k.BooLib.Media;

public enum VideoResolution {
    SD, HD, FHD, QHD, UHD
}
public enum PresetQuality {
    Low, Std, High
}

public enum SupportedCodec {
    AVC, HEVC,
}

public class GuidelineBasis {
    public class Bitrates {
        uint Low;
        uint Std;
        uint High;
        public Bitrates(uint low, uint std, uint high) {
            Low = low;
            Std = std;
            High = high;
        }
        public uint this[PresetQuality q] => q switch { 
            PresetQuality.Low=>Low,
            PresetQuality.Std=>Std,
            PresetQuality.High=>High,
            _=>Std
        };
    }

    public readonly VideoResolution Resolution;
    public readonly uint Width;
    public readonly uint Height;

    public readonly Bitrates AVC;
    public readonly Bitrates HEVC;

    public Bitrates this[SupportedCodec c] => c switch {
        SupportedCodec.AVC => AVC,
        SupportedCodec.HEVC => HEVC,
        _ => AVC
    };
    public ulong Pixels => (ulong)Width * (ulong)Height;
    public GuidelineBasis(VideoResolution res, uint width, uint height, Bitrates avc, Bitrates hevc) { 
        Resolution = res;
        Width = width;
        Height = height;
        AVC = avc;
        HEVC = hevc;
    }

    public static GuidelineBasis SD = new GuidelineBasis(
        VideoResolution.SD, 720, 480, 
        avc:  new Bitrates(1_200_000, 2_000_000, 3_500_000),
        hevc: new Bitrates(750_000, 1_400_000, 2_400_000));
    public static GuidelineBasis HD = new GuidelineBasis(
        VideoResolution.HD, 1280, 720, 
        avc: new Bitrates(2_200_000, 4_000_000, 6_500_000),
        hevc: new Bitrates(1_500_000, 2_800_000, 4_500_000));
    public static GuidelineBasis FHD = new GuidelineBasis(
        VideoResolution.FHD, 1920, 1080,
        avc: new Bitrates(4_000_000, 6_500_000, 12_000_000),
        hevc: new Bitrates(2_600_000, 4_500_000, 7_500_000));
    public static GuidelineBasis QHD = new GuidelineBasis(
        VideoResolution.QHD, 2560, 1440,
        avc: new Bitrates(8_000_000, 13_000_000, 20_000_000),
        hevc: new Bitrates(4_800_000, 8_000_000, 13_000_000));
    public static GuidelineBasis UHD = new GuidelineBasis(
        VideoResolution.UHD, 3840, 2160,
        avc: new Bitrates(20_000_000, 32_000_000, 50_000_000),
        hevc: new Bitrates(11_500_000, 20_000_000, 32_000_000));
    public static GuidelineBasis[] AllBasis = [SD,HD,FHD,QHD,UHD];
    public static GuidelineBasis GetBasisFor(uint width, uint height) {
        var pixels = (ulong)width * (ulong)height;
        return AllBasis.FirstOrDefault(it => pixels <= it.Pixels) ?? UHD;
    }
    public static GuidelineBasis GetBasisOf(VideoResolution r) {
        return AllBasis.First(it => it.Resolution == r);
    }
}

public class BitrateGuideline {
    public static uint CalculateVideoBitrate(
        SupportedCodec codec,
        uint width,
        uint height,
        PresetQuality preset,
        uint fps) {
        var basis = GuidelineBasis.GetBasisFor(width, height);
        var bitrate = basis[codec][preset];
        if (fps > 30) {
            // 30fps を超える場合（例: 60fps）は 1.45倍 に補正
            double multiplier = fps >= 60 ? 1.45 : 1.0 + ((fps - 30) / 30.0) * 0.45;
            bitrate = (uint)(bitrate * multiplier);
        }
        return bitrate;
    }
    public static uint GetVideoBitrate(
        VideoResolution resolution,
        SupportedCodec codec,
        PresetQuality preset,
        uint fps) {
        var basis = GuidelineBasis.GetBasisOf(resolution);
        var bitrate = basis[codec][preset];
        if (fps > 30) {
            // 30fps を超える場合（例: 60fps）は 1.45倍 に補正
            double multiplier = fps >= 60 ? 1.45 : 1.0 + ((fps - 30) / 30.0) * 0.45;
            bitrate = (uint)(bitrate * multiplier);
        }
        return bitrate;
    }
}
