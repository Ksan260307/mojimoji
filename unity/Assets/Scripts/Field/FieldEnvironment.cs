using UnityEngine;
using UnityEngine.Rendering;

namespace Mojimoji
{
    /// <summary>
    /// フィールドの 空・きり・光 をかえる（配置ファイルの env）。
    /// 空のマテリアルは 複製して使う（エディタで 遊んでも アセットを かきかえない）。
    /// </summary>
    public static class FieldEnvironment
    {
        static Material _sky;
        static Material _skySource;

        public static void Apply(EnvData env, Material skySource)
        {
            if (env == null) env = new EnvData();
            var d = new EnvData();
            Color top = EnvData.Hex(env.skyTop, EnvData.Hex(d.skyTop, Color.cyan));
            Color horizon = EnvData.Hex(env.skyHorizon, EnvData.Hex(d.skyHorizon, Color.white));
            Color bottom = EnvData.Hex(env.skyBottom, EnvData.Hex(d.skyBottom, Color.white));

            if (skySource != null)
            {
                if (_sky == null || _skySource != skySource)
                {
                    _sky = new Material(skySource) { name = skySource.name + " (field)" };
                    _skySource = skySource;
                }
                _sky.SetColor("_Top", top);
                _sky.SetColor("_Horizon", horizon);
                _sky.SetColor("_Bottom", bottom);
                _sky.SetFloat("_Stars", Mathf.Clamp01(env.stars));
                RenderSettings.skybox = _sky;
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = EnvData.Hex(env.fog, horizon);
            RenderSettings.fogStartDistance = env.fogStart > 0 ? env.fogStart : d.fogStart;
            RenderSettings.fogEndDistance = env.fogEnd > RenderSettings.fogStartDistance ? env.fogEnd : RenderSettings.fogStartDistance + 200f;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = EnvData.Hex(env.ambientSky, EnvData.Hex(d.ambientSky, Color.gray));
            RenderSettings.ambientEquatorColor = EnvData.Hex(env.ambientEquator, EnvData.Hex(d.ambientEquator, Color.gray));
            RenderSettings.ambientGroundColor = EnvData.Hex(env.ambientGround, EnvData.Hex(d.ambientGround, Color.gray));

            var sun = Sun();
            if (sun != null)
            {
                sun.color = EnvData.Hex(env.sun, Color.white);
                sun.intensity = env.sunIntensity > 0 ? env.sunIntensity : d.sunIntensity;
                sun.transform.rotation = Quaternion.Euler(env.sunPitch, env.sunYaw, 0f);
            }
        }

        public static Light Sun()
        {
            if (RenderSettings.sun != null) return RenderSettings.sun;
            foreach (var l in Object.FindObjectsByType<Light>())
                if (l.type == LightType.Directional)
                {
                    RenderSettings.sun = l;
                    return l;
                }
            return null;
        }
    }
}
