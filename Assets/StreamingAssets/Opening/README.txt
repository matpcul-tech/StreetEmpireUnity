Opening video

The approved One Block opening (v3) is here:

    Assets/StreamingAssets/Opening/one-block.mp4

It is stored with Git LFS, so a clone needs git lfs pull to get the real file.

That is the only path the game reads (OpeningVideo.RelativePath).
Replace the file. Do not rename it and do not add a second clip.

Spec the player is built for:
    1280 x 720
    H.264
    about 50 seconds
    about 20 MB

Android and WebGL both play it from this StreamingAssets folder by URL.
If one-block.mp4 is missing, the game starts straight into play and does not log an error.

The title screen (Boot scene) has Watch Opening, which plays this clip and comes back to the title. New Game wipes the save,
then plays the clip before Bag Back. Continue never plays it.
Every step logs with [OpeningVideo] (adb logcat -s Unity).

On WebGL the browser may block sound until the first tap. That tap starts the clip.
The next tap skips it. On Android the clip starts by itself and a tap skips it.
