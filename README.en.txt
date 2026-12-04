Beacon Launcher

Made By D-D. When sharing Beacon Launcher, keep the D-D credit and do not present the application as your own work.

Beacon Launcher lets you install and manage a Project Zomboid dedicated server on Windows. Server files, world saves, and mods stay on the host computer. Keep the host computer and server running whenever friends want to join.

This guide uses the English interface in Beacon Launcher 1.67. Select English from the Language menu in the top-right corner. Türkçe kılavuz (README.tr.txt)

1. Install the server

1. Open BeaconLauncher-1.67.exe.
2. On the Server page, choose Server saves → New save and name your world. If you already have a server profile, use the save dropdown to select it.
3. Under Installation preferences, choose where to install the server files or keep the default folder. Leave Steam branch blank for the stable release, or enter legacy41 for Build 41. Players need a game build compatible with the server.
4. Click Install / Update. On the first installation, Knox downloads SteamCMD and the dedicated server. Wait for the Console to report that the server files are ready.
5. Click Server → Start. If the game asks for an administrator password, enable Hide input in Console, submit your password, and submit it again when asked to confirm. This sets the password for the in-game admin account.
6. The server is ready when the header shows Online. To edit settings, click Server → Save and stop and wait for Offline.

Maximum Java memory (GB) sets the server’s Java heap limit for the next launch. For example, 8 sets an 8 GB limit. Leave enough memory for Windows and for the game if you also play on the host computer.

2. Let friends join

Choose a connection method under Network. Players on the same home network can use the Local network address under Server → Server connection details.

If you have a static public IP

1. Click Network → Static IP → Start with static IP. Knox attempts to add a Windows Firewall UDP rule and map the ports on your router using UPnP. Windows may request administrator approval the first time.
2. Go to Server → Server connection details → Get public IP. Click Copy address on the Internet row to copy the public IP and game port together.
3. In Project Zomboid, have your friends open Join and enter the IP address and game port in their respective fields. If you set a password under Player access, share it with them too.

If UPnP fails, enable UPnP on your router or manually forward the profile’s two UDP ports to the host computer’s local IP address. The defaults are UDP 16261 and UDP 16262. Players enter the game port, 16261 by default. Test with someone outside your home network. Project Zomboid server ports (https://pzwiki.net/wiki/Dedicated_server#Forwarding_required_ports)

If you do not have a static IP or cannot forward ports

Use Playit under Network → Without static IP · Tunnel. The first setup requires linking your Playit account and creating a tunnel once.

1. Click Download and open Playit. Follow the instructions in the Playit window to link your account.
2. Click Open Playit dashboard and create a Project Zomboid tunnel for this computer. Playit assigns two consecutive ports. Set the tunnel’s local game port to the first assigned public port. For example, if the first port is 10233, the second is 10234. Playit’s Windows setup guide (https://playit.gg/support/project-zomboid-windows/)
3. Paste the numeric IPv4:port address from the Playit dashboard into Knox and click Start with tunnel. Knox remembers the address for that profile and launches the server with the tunnel’s ports. Use the same button on subsequent launches.
4. Click Copy tunnel address and share it with your friends. They enter the IP and port in Join and leave Use Steam Relay off. Only the host runs Playit. Keep it open while people are playing.

If you have a dynamic public IPv4 address and can forward ports, the direct setup under Static IP can also work. Share the new public address whenever it changes. If your ISP uses CGNAT, use the tunnel when router forwarding alone cannot make the server reachable.

3. Add Steam Workshop mods

1. Stop the server with Save and stop.
2. Open Mods. The selected profile’s saved lists load automatically.
3. Click Add mod. Type a mod name or Workshop ID in the window; results appear as you type. Click Add for the item you want.
4. To import a collection, paste its Steam Workshop link into the collection card and fetch it. Review the returned items and modules before adding them.
5. Click Save mods, then start the server. The game downloads missing Workshop items at startup. The first modded launch may take a while. Look for Workshop: download in Console to see the current item’s progress, and wait for Online.

A Workshop item can contain multiple modules, so Workshop items and Unique active mod IDs can show different totals. If the Steam description does not provide a mod ID, find its id= value in mod.info and add it under Active mod IDs. Add any required dependencies listed on the mod’s Workshop page.

- Auto-sort load order applies the ordering rules available in the local mod files. Click Save mods afterward. For newly added mods, these files may only be available after the first download.
- Check and update mods checks the saved Workshop list while the server is offline. If updates are needed, Knox starts the game server to download them and stops it once the game is ready.
- Open mod files opens the selected Workshop item’s folder on the Files page. Workshop updates can overwrite edits made to installed mod files.

4. Everyday use

- Check server status — Look for Starting, Online, Stopping, or Offline in the header.
- Set a password for players — Server → Player access → Save password. Save an empty field to remove the join password.
- Edit PvP, player limits, and profile settings — Server settings → Settings list → Save settings. Hover over a setting for its description when available.
- Edit zombie, world, and mod settings — Open Sandbox and mod settings. Choose Game settings or Mod settings, then click Save Sandbox settings. Mod settings appear after the mod writes them to the profile’s Sandbox file.
- Edit a file or open its folder — Double-click a text file under Files. With the server offline, press Ctrl+S to save. Use Show selection in Explorer to locate it.
- Make a player an administrator — While the server is running, open Administration, select a player who has connected before, and click Make admin.
- Create or switch worlds — Use Server → Server saves. Delete save moves the world, character saves, and server database to a backup folder.
- Shut down the server — Click Server → Save and stop. Wait for Offline before closing Knox.

Where are the files?

- Default server installation %LOCALAPPDATA%\KnoxLauncher\DedicatedServer
- Server profiles %USERPROFILE%\Zomboid\Server
- World saves %USERPROFILE%\Zomboid\Saves\Multiplayer
- Workshop mods steamapps\workshop\content\108600 under your chosen server installation folder
- Local mods %USERPROFILE%\Zomboid\mods

Troubleshooting

- Stuck on Starting. Check Console for an administrator password prompt or an ongoing Workshop download.
- Players can join on the home network but cannot join over the internet. Check the Windows Firewall rule and the forwarding for both ports. If your ISP uses CGNAT, try Without static IP · Tunnel.
- Workshop version mismatch. Stop the server and run Check and update mods. Players should also let their Steam Workshop downloads finish.
- A mod does not appear. Verify the numeric Workshop item ID and the text mod ID in their respective fields. Check dependencies and game build compatibility.

Search added mods filters your existing list by name or Workshop ID. Add mod searches Workshop for new mods. Missing names and artwork are fetched online and cached.

5. Automatic launcher updates
The launcher checks GitHub for a new release at startup. If available, it asks whether you want to update. Choosing No skips the download. Choosing Yes downloads and verifies the package with SHA-256, installs it and restarts the launcher. The current version appears below Made By D-D in the bottom-left corner. The previous EXE is kept with a .previous suffix. The EXE path and shortcuts stay the same; the version in the filename may remain unchanged. Use a writable folder. Network failures leave the current version usable.

Administration: Select a player to kick or ban. Select a banned player in the lower list and click Unban player. The server must be online.





6. ZombieBuddy and Viewpoint Trauma server support (1.67)
Enable ZombieBuddy and your mods, click Save mods, then start the server. Knox prepares the tested ZombieBuddy 2.3.4 runtime automatically. If a matching local copy is unavailable, it downloads the official GitHub package and verifies its SHA-256 hash. The first download requires internet access.
Server runtime files are stored in .knox-zombie-buddy inside the installation folder. The original StartServer64.bat and Workshop JARs are not modified. Knox stops if a customized startup script already contains a conflicting Java agent.
The server-detection compatibility fix automatically skips JARs declared under media/java/client in mod.info. In the tested Trauma package, Viewpoint.jar and TraumaVisceral.jar are skipped while TraumaSyncServer.jar loads. Keep the package's Sync mod enabled too.
New or changed Java mods require approval in Console, with the mod name and file hash shown. For a trusted mod, answer y to 'Allow this Java mod to load?' and click Send; answer n to reject it. Answer y to 'Save this decision to disk?' to remember the choice for that server profile. You do not need to reject graphics JARs individually; they are normally skipped before approval.
This integration is for dedicated servers. Players still need their client-side ZombieBuddy installation and required mods. Compatibility was verified with Project Zomboid 42.22.2, ZombieBuddy 2.3.4 and the Viewpoint Trauma MP test package. Future loader versions require separate validation.

Administration: Select a player and click Remove admin to restore regular player access. The server must be online and ready. Settings load automatically for the selected profile; Load from disk buttons have been removed.

