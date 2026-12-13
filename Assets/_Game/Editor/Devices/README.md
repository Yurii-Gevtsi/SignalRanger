# Device Simulator profiles

Select **Samsung Galaxy A56 5G** in the Simulator device dropdown. If the dropdown was already open during import, close and reopen it.

This editor-only profile uses a 1080 x 2340 screen. The approximate physical density, 385 DPI, is calculated from the 6.7-inch full-rectangle diagonal in [Samsung's specifications](https://www.samsung.com/uk/smartphones/galaxy-a/galaxy-a56-5g-awesome-lightgrey-256gb-sm-a566bzaceub/?modelCode=SM-A566BZACEUB). This is not a measurement of the phone's Android-reported logical density.

The profile follows [Unity's device definition format](https://docs.unity3d.com/6000.5/Documentation/Manual/device-simulator-adding-a-device.html). With orientations omitted, Unity supports all orientations and assumes the full screen is safe. Camera cutout geometry, rounded corners, navigation-bar insets and a decorative frame are not modeled because measurements from the physical device are not available. Use this profile for resolution/aspect-ratio layout checks; validate safe areas and performance on the actual phone.

The OS is set to Android without assuming the user's installed Android version. Hardware capability values are deliberately left unspecified.
