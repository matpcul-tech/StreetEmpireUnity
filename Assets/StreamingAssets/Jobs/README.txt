Job intro clips

One lip-synced intro clip per job kind lives here, stored with Git LFS (a clone needs git lfs pull to get the real files):

    Assets/StreamingAssets/Jobs/job-<kind>.mp4

The kinds are hook, collect, fetch, chop, deliver, take, own, tail, chase, race, beat, hit, defend and escape
(the same names as JobCutscene.Kinds). The game reads only these paths (JobVideo.RelativePath).
Replace a file to change a clip. Do not rename it.

Spec each clip is built for:
    1280 x 720, H.264 video, AAC audio
    about 10 seconds, about 3 MB
    moov atom at the front (ffmpeg -movflags +faststart), so a phone can start it without reading the whole file

When one plays:
    the first mission of each kind that the player starts, once per New Game
    a tap skips it
    a retry of the same job never plays it again
    missions that share a kind but have no clip of their own always keep the in-engine intro shot
    (JobVideo.NoClipIndexes: Blue Notice, Dock Pickup, Hot Cargo, Gold Standard, Run the City)

If a file is missing, will not prepare, or takes longer than 12 seconds, the in-engine intro shot plays instead and the kind
is not marked seen, so the next mission of that kind tries the clip again.
The outro and fail shots are not clips.

The seen list is saved with the game (PlayerPrefs key jobvideo.seen) and SaveGame.Wipe clears it, so a New Game plays each clip again.
Every step logs with [JobVideo] (adb logcat -s Unity).
