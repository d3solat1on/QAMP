# CHANGELOG
# (21.12.2026) Verison 1.8.8.7:
    - Spectrum optimization.  
    - Added the ability to change button icons.
    - You can now scan the database for broken or non-existent paths and remove them.  
    - A separate white app icon has been added for use when the white theme is enabled.
    - Added support for opening files of the following types: ".m3u", ".m3u8", ".pls", ".wpl", ".asx", ".xspf", opening such files creates a temporary playlist.  
    
# (04.12.2026) Version 1.8.8.6:
    - Additional information about the track itself has been added to the "Track Details" window.  
    - The tray icon can be replaced or hidden.  
    - An option to enable an auto-equalizer has been added.  
    - The spectrum visualizer has been migrated from a third-party library, ScottPlot, to a custom, lightweight WPF control.

# (27.11.2026) Version 1.8.8.5:
    - Minor spectrum optimization.  
    - The bottom control panel can be moved to the top.
    - The playlist panel can be swapped with the "Now Playing" panel.
    - The playlist panel can be hidden.
    - The NowPlaying panel can be hidden.  
    - The settings window has been redesigned.  
    - Added the dynamic playlists.  

# (21.11.2026) Version 1.8.8.4:
    - Added the ability to display track information in Discord, including: position, duration, title, album, artist, and album art.  
    - Lyricsify has been added as a fallback site for finding song lyrics, in case LRCLIB fails to find them.  
    - Added the option to replace the image on the bottom and top panels.  
    
# (09.11.2026) Version 1.8.8.3:
    - Fixed the position of the Notification window.  
    - Fixed a bug that occurred when switching between WASAPI mode and the standard stream (and vice versa).  
    - Optimized native data exchange for analysis: removed excessive array copying and memory allocation by utilizing `Span<T>` within `LibraryImport`.  
    - Minor app improvements.  

# (07.11.2026) Version 1.8.8.2:
    - Added the ability to remove the cover art from a track.  
    - Support for playing 'opus' format files has been added.  
    - Added support for changing the custom background via drag-and-drop.  

# (06.11.2026) Version 1.8.8.1:
    - Added the ability to create folders for playlists.  
    - Minor application optimization.  
    
# (03.11.2026) Version 1.8.8.0:
    - A critical bug has been fixed: user files—such as background images, localization files, themes, and more—are now stored in AppData.   

# (03.11.2026) Version 1.8.7.9:
    - The application windows have been brought to a consistent style.  
    - The context menu has also been brought to a consistent style.  
    - Added the ability to add languages.  
    
# (02.11.2026) Version 1.8.7.8:
    - Optimizing memory and string handling: Implementing `Span<T>` and `ReadOnlySpan<char>` in key data-processing algorithms to reduce the load on the GC (garbage collector) and accelerate computations.  
    - Updated P/Invoke: `DllImport` has been replaced with the modern `[LibraryImport]` source generator for interacting with the C++ library `QampCore.dll`, which reduces the overhead of calling native code.  
    - Splitting monolithic classes: The `DatabaseService.cs` and `PlayerService.cs` classes have been broken down into partial modules to improve readability, maintainability, and the project's architecture.  
    - WPF Resource Polish: Added calls to Freezable.Freeze().  
    - New display mode: A third spectrum type has been added — CenteredBars (symmetrical/centered bars featuring a peak effect and smooth fade-in/fade-out animation).  
    - New console commands:  
    - getfpsspectrum - get the FPS value for the spectrum.   
    - setfpsspectrum - set the FPS value for the spectrum.   
    - Command History (History Navigation): Added the ability to navigate through previously entered commands using the Up and Down arrow keys.  
    - Localization files have been updated.  
    
# (31.10.2026) Version 1.8.7.7:
    - Added a new comands for the console: changeformatlibrary, changeaccentcolor, lyricsmode, clearcache and more. 
    - Minor changes to the GUI.

# (27.10.2026) Version 1.8.7.6:
    - Added a new comands for the console: mute, unmute, trackinfo, createplayst, exit.  
    - Most of the "unnecessary" information from the console has been removed.  

# (25.10.2026) Version 1.8.7.5:
    - Volume adjustment has been changed: from 0 to 10%, the volume now changes in one-percent increments.  
    - A console has been added for controlling the player without using a mouse (Beta). You can view the available commands by using the `help` command.  

# (16.10.2026) Version 1.8.7.4:
    - The "Statistics" window has been improved. More detailed information about the music library has been added.  

# (13.10.2026) Version 1.8.7.3:
    - Switching between themes is now possible without restarting the application.

# (12.10.2026) Version 1.8.7.2:
    - Added the ability to save custom equalizer settings.  
    - A "Show track in folder" button has been added to the context menu.

# (10.10.2026) Version 1.8.7.1:
    - You can hover your mouse over the album title, artist, etc., in the right panel (Now Playing) to see the full name if it doesn't fit.

## (09.10.2026) Version 1.8.7:
    - Added WASAPI mode.  
    - Added the ability to change the app's font. (Beta)  
    
## (04.10.2026) Version 1.8.6:
    - The track playback counter logic has been reworked.  
    - A playback history window for tracks has been added.  
    - The crossfade for tracks added.  

## (26.08.2026) Version 1.8.5:
    - Added gradient to spectrogram.   
    - Added a second type of sound visualization.

## (07.08.2026) Version 1.8.4:
    - Added support for moving tracks in a playlist (Custom sorting).  
    - Improved image caching. 

## (24.07.2026) Version 1.8.3:
    - The monolithic MainWindow.cs has been split into partial files by feature (lyrics, queue, search, etc.).  

## (17.07.2026) Version 1.8.3:
    - Queue logic has been optimized.  
    - Overall, application performance has been optimized.

## (13.07.2026) Version 1.8.2:
    - Added manage the queue of tracks in the playing playlist.  
    - Also, after saving track tags, the data is immediately updated in the TracksDataGrid.  
    
## (09.07.2026) Version 1.8.1:
    - LyricsMode performance has been optimized.  
    - Optimized cover caching.  
    - The application has been optimized. The LogException method is now only called in the catch block or in the event of an application crash.  
    - The MediaControlsManager class has been modified.  
    - Added DragDrop support.  
    - Now also edit and save tags for a playing track.    

## (04.07.2026) Version 1.8.0:
    - The Settings window has been redesigned.  
    - To improve performance, track and playlist artwork is now cached.  
    - Most app elements now use StaticResource instead of DynamicResource. There were too many issues with on-the-fly theme switching and custom backgrounds.  
    - The audio engine has been improved.  
    - Localization files have been updated.

## (24.06.2026) Verison 1.7.9:
    - Fixed a bug with the "Play Track" item in the DataGrid context menu.  
    - The project was cleaned of old files and converters.  
    - Now, if a user deletes a track from a playlist and that track isn't stored in any other playlists, it is completely removed from the database.  
    - The "Select device for audio output" function now functions correctly.  

## (23.06.2026) Version 1.7.8:
    - Added the ability to change hotkeys.  
    - Minor GUI fixes.  

## (20.06.2026) Version 1.7.7:
    - Added the ability to change the background of the application.  
    - The ability to change the rounding of objects, such as buttons, context menus, windows, and more, has also been added.

## (16.06.2026) Version 1.7.6:
    - Localization files have been updated.  
    - Fixed a bug in the Track Details window (Color scheme).  
    - A scrolling bug has been fixed in the Statistics Window.  
    - The Settings window has been brought into a consistent style.  
    - The project has migrated to a new platform: dotnet 11.  
    - A "Favorites" playlist is also created with an English title and description.

## (12.06.2026) Version 1.7.5:
    - Minor optimizations have been made to the application.  
    - Fixed a bug with adding files to a playlist.
    - The left "Playlists" column is now also compact if compact mode is selected in the settings.  
    - Removed old files from the project.

## (07.06.2026) Version 1.7.4:
    - Added English language support (The Favorites playlist is created with a Russian title and description, this will be fixed later xD).  
    - Support for more audio formats has also been added.  

## (02.06.2026) Version 1.7.3:
    - A new window for sound settings has appeared.  
    - The equalizer has been redesigned.  
    - Various audio parameters have been added, such as: Reverb, Echo, Vocal Boost, Tempo and Pitch Shift, and more.  
    - A new column has been added to the track database: BPM.
    - A new button has been added to the "Track Details" window in the track tag editing mode: find out the track's BPM.  
    - Added the ability to add your own themes to the application, in addition to dark and light.  
    - Native audio processing core (`QampCore.dll`): All mathematical calculation logic, logarithmic frequency distribution, and FFT decibel normalization have been completely ported to C++. This allows for maximum audio stream processing speed and zero memory allocation in the managed heap (Garbage Collector).  
    - Gravity physics: Native calculation of spectral band fall inertia and free-fall peak point physics (with a delay at the top) have been implemented in C++.  
    - Rendering Optimization: The `ScottPlot 5` component has been switched to non-interactive mode (`NonInteractive`) with the Y (0.0 - 1.0) and X axes rigidly fixed. The graphics engine now exclusively displays ready-made data arrays on the screen, without wasting resources on unnecessary calculations and processing mouse events. The Spectre consistently delivers a respectable 180 FPS on high-Hz monitors. (I've personally verified this.)  
    - Added MemoryOptimizer class to remove cache from RAM after closing heavy windows.  

## (01.06.2026) Version 1.7.2:
    - New notification system (Toast Notifications): Notifications are divided into two types. New lightweight notifications have been added for successful routine actions (saving tags, adding a track to favorites, creating a playlist). They smoothly slide in from the bottom of the screen, change statuses in real time, and don't require clicking buttons. Modal windows with an "OK" button now appear only when critical errors occur, so the text can be easily read or copied.  
    - Library panel redesign: The "LIBRARY" label in the left column is now neatly centered. All playlist control buttons are now arranged in a single symmetrical row and automatically adjust to the full panel width.  
    - New feature: A "Sort playlists" button has been added to the library control panel for quickly organizing playlists.  
    - Asynchronous data loading: The processes of reading metadata and loading information in the "Playlist Details" window have been switched to asynchronous. Heavy disk operations no longer block or freeze the main player interface.  
    - Dynamic Art Placeholders: When a playlist lacks custom art, the ShowInfoPlaylist window now automatically renders a neat vector placeholder geometry instead of the empty space. This is the exact same logic as the "Edit Playlist" window.  
    - Removed old png files from the project.

## (28.05.2026) Version: 1.7.1:
    - A "Open Spectrum in Full Screen" button has been added to the bottom control panel.  
    - BASS registration data has been moved to a separate file. More details in readme.md.   
    - Placeholders are now created instead of cover art for playlists that don't have cover art. Placeholders are updated with the app's primary color.  
    - Methods responsible for track cover art have been removed from MediaControlsManager. They weren't working anyway.  

## (26.05.2026) Version: 1.7.0:  
    - Architectural transition: The NAudio library and associated legacy components have been completely removed. The audio engine has been completely migrated to the stable and high-performance low-level BASS.NET platform.  
    - Dependency Cleanup: The project has been completely cleaned of unused and duplicated code from old audio modules.  
    - System Media Transport Controls (SMTC): Support for the Windows 11 system audio control overlay has been successfully implemented.  
    - Integration via background audio session: Bypass operating system limitations for unpackaged Win32 applications using the background model of MediaPlayer. The Windows notification shade now instantly recognizes the player.  
    - Metadata synchronization: Added transfer of track title, artist name, and album name, as well as dynamic updating of the window title.  
    - Media key support: Playback controls (Play, Pause, Next, Previous) now work fully with the keyboard, headphones, and Windows system tray buttons.  
    - Style Unification: A unified visual style has been created and implemented for the DataGrid components and all control buttons outside the bottom panel.  
    - System Tray Update: The tray menu has been completely rewritten and modernized using the H.NotifyIcon.Wpf library, ensuring stable behavior and native responsiveness.  
    - Assembly Metadata: Fixed an issue where the player would appear as "Unknown Application" in the system — AssemblyInfo metadata and the executable file icon are now tightly synchronized with the OS.
    - Change of target platform: The project has been updated to the modern .NET 10.0-windows with an explicit indication of the target SDK version (10.0.19041.0).  
    - Memory optimization (Garbage Collection): Implemented fine-tuning of GC for the desktop player (<ServerGarbageCollection>false</ServerGarbageCollection> and <GarbageCollectionAdaptation>1</GarbageCollectionAdaptation>), reducing RAM consumption in the background.  
    - Fast startup (Ahead-Of-Time): Enabled the <PublishReadyToRun>true</PublishReadyToRun> flag to pre-compile the application into source code, which significantly accelerated the cold start of the player.  

## (22.05.2026) Version: 1.6.8:  
    - The audio engine has changed from NAudio to Bass.net. Unlike NAudio, which ran within a managed .NET environment, BASS is compiled in pure C/Assembly. Audio decoding now occurs natively, with virtually zero latency and minimal CPU load.  
    - This has improved the performance of the spectrogram.  
    - The equalizer is currently not working correctly.  

## (22.05.2026) Version: 1.6.7:  
    - Now the right panel is empty if there is no track, like the bottom left part (for example, if the database is empty).  
    - The "Detailed Playlist Information" window now shows more data (track ID, as well as the time it was added to the playlist, down to the second).  
    - The code has been optimized, resulting in the garbage collector running less frequently, reducing CPU and memory load.  

## (20.05.2026) Version: 1.6.6:  
    - Changed track tags are now saved correctly in the database.  
    - Accordingly, the central DataGrid is also updated correctly.  
    - Now all buttons are made in a uniform style (I hope).  
    - The Detailed Track Information window now correctly returns focus after closing.  
    - Improved Full-screen spectrum mode.  
    - Minor bugs have been fixed.  

## (18.05.2026) Version: 1.6.5:  
    - Added a "Detailed Playlist Information" window.  
    - Buttons have been improved.  
    - Full-screen spectrum mode has been added (Beta). Opens and closes with the keyboard shortcut ctrl + w.  
    - The GOST_TYPE_A font has been added to the program resources (for those who don't have the font installed on their system).  
    - The mini window has been fixed so that it does not steal focus from the active window.  

## (13.05.2026) Version: 1.6.4:  
    - Now all buttons are made in a single style (wow......).  

## (26.04.2026) Version: 1.6.3:  
    - The cover of the "Favorites" playlist now adapts to the main color of the app.  
    - Fixed some UI bugs.  
    - Added automatic startup function with the system.  

## (20.04.2026) Version: 1.6.2:  
    - Fixed a bug with updating colors in the spectrum.  
    - Fixed a bug with updating icons in Control Panel.  
    - The statistics window is now updated without re-opening the player.  

## (19.04.2026) Version: 1.6.1:  
    - The logic for adding a folder to a playlist has been fixed (probably, maybe not).  
    - Added information about memory consumption to the Settings window.  
    - Now settings.json, app_info.log, and crash_log.txt are stored in the same folder as library.db. This is done for portability, as well as to solve the issue of write blocking when installing the player in system folders (e.g., Program Files) and ensures stable operation of settings autosaving without administrator rights.  
    - Fixed Lyrics Mode and added hot keys (Home, End, PageUp, PageDown).  

## (18.04.2026) Version: 1.6.0:  
    - The "Statistics" window has been improved. It now displays the most-listened-to artist and the top 10 unlistened tracks.  