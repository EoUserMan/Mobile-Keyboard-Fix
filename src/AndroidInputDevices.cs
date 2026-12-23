using UnityEngine;

internal static class AndroidInputDevices
{
    private const int SourceKeyboard = 0x00000101;
    private const int SourceMouse = 0x00002002;

    public static bool HasPhysicalKeyboard()
    {
        return HasPhysicalSource(SourceKeyboard);
    }

    public static bool HasPhysicalMouse()
    {
        return HasPhysicalSource(SourceMouse);
    }

    private static bool HasPhysicalSource(int requiredSource)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaClass inputDeviceClass = null;
        try
        {
            inputDeviceClass = new AndroidJavaClass("android.view.InputDevice");
            int[] deviceIds = inputDeviceClass.CallStatic<int[]>("getDeviceIds");
            if (deviceIds == null)
                return false;

            foreach (int id in deviceIds)
            {
                AndroidJavaObject device = null;
                try
                {
                    device = inputDeviceClass.CallStatic<AndroidJavaObject>("getDevice", id);
                    if (device == null)
                        continue;

                    bool isVirtual = device.Call<bool>("isVirtual");
                    if (isVirtual)
                        continue;

                    int sources = device.Call<int>("getSources");
                    if ((sources & requiredSource) == requiredSource)
                        return true;
                }
                catch
                {
                    // A device can disappear while Android is enumerating it.
                }
                finally
                {
                    device?.Dispose();
                }
            }
        }
        catch
        {
            // Android may deny access on some customized runtimes.
        }
        finally
        {
            inputDeviceClass?.Dispose();
        }
#endif
        return false;
    }
}
