# OIIA hotfix

- 96×432 RGBA, 6 vertical 96×72 frames, paw pivot (48,64). Three screenshot views plus their mirrors. No runtime pixelation.
- 10 clicks / 120 ticks. 342-tick fixed gag: 12-tick lead-in, 17 complete rotations at 3 ticks per frame, 24-tick lead-out. Extra clicks during playback are ignored; 60-tick cooldown after playback.
- Positional optional audio, owner only, no pitch randomization; quiet mode mutes it. Missing asset is safe.
- To add the sound, download the short `oiia oiia Sound` clip (not the full song) and save as `Content/Pets/Familiar/Assets/Sounds/OIIA.mp3`. A WAV or OGG with the same base name is also supported by tModLoader. Only one format at a time. The clip was not accessible from the build environment; original provenance and exact length have not been independently confirmed.
- Audio source: https://www.myinstants.com/en/instant/oiia-oiia-sound-92058/ (user-uploaded repost). Do not publish third-party audio without appropriate rights.
- Local play test: spawn pet, tap once (hearts), tap ten times in two seconds (six-frame yaw loop + fixed speech bubble), spam again (no reset), wait for end (normal movement), disable meme/leave range (cancel), repeat with and without optional audio. Check no black background in bright and dark scenes. tModLoader compilation and gameplay not run here.
