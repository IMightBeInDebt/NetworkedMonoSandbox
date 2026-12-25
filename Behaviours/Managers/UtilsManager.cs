#nullable enable
using GorillaLocomotion;
using UnityEngine;

namespace MonoSandbox.Behaviours.Managers;

public class UtilsManager
{
    public static void YesRain()
    {
        for (int i = 0; i < BetterDayNightManager.instance.weatherCycle.Length; i++)
            BetterDayNightManager.instance.weatherCycle[i] = BetterDayNightManager.WeatherType.Raining;
        NoSnow();
    }

    public static void NoRain()
    {
        for (int i = 0; i < BetterDayNightManager.instance.weatherCycle.Length; i++)
            BetterDayNightManager.instance.weatherCycle[i] = BetterDayNightManager.WeatherType.None;
    }

    public static void YesSnow() // directly ripped from seralyth so like
    {
        SetSnow(true);
        NoRain();
    }

    public static void NoSnow() => SetSnow(false);

    private static void SetSnow(bool on)
    {
        GameObject weather = GameObject.Find("Environment Objects/LocalObjects_Prefab/Forest/Environment/WeatherDayNight");
        if (weather == null) return;
        GameObject snowObject = weather.transform.Find("snow").gameObject;
        snowObject.SetActive(on);
        snowObject.transform.position += Vector3.one * (on ? 0.004f : -0.004f);
        snowObject.GetComponent<TimeOfDayDependentAudio>().enabled = !on;
        snowObject.transform.Find("snow partic").gameObject.SetActive(on);
    }

    public static void SetWeather(int weather)
    {
        switch (weather)
        {
            case 0: YesRain(); break;
            case 1: NoRain(); break;
            case 2: YesSnow(); break;
            case 3: NoSnow(); break;
        }
    }

    public static void CreateBalls()
    {
        GameObject primitive1 = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        UnityEngine.Object.Destroy(primitive1.GetComponent<Rigidbody>());
        UnityEngine.Object.Destroy(primitive1.GetComponent<SphereCollider>());
        primitive1.transform.localScale = new Vector3(0.1f, 0.1f, 0.1f);
        primitive1.transform.position = GTPlayer.Instance.RightHand.GetCurrentHandPosition();
        primitive1.GetComponent<Renderer>().material.shader = Shader.Find("GorillaTag/UberShader");
        primitive1.GetComponent<Renderer>().material.color = new Color32(215, 225, 239, 110);;
                
        GameObject primitive2 = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        UnityEngine.Object.Destroy(primitive2.GetComponent<Rigidbody>());
        UnityEngine.Object.Destroy(primitive2.GetComponent<SphereCollider>());
        primitive2.transform.localScale = new Vector3(0.1f, 0.1f, 0.1f);
        primitive2.transform.position = GTPlayer.Instance.LeftHand.GetCurrentHandPosition();
        primitive2.GetComponent<Renderer>().material.shader = Shader.Find("GorillaTag/UberShader");
        primitive2.GetComponent<Renderer>().material.color = new Color32(215, 225, 239, 110);;
                
        UnityEngine.Object.Destroy(primitive1, Time.deltaTime);
        UnityEngine.Object.Destroy(primitive2, Time.deltaTime);
    }
}