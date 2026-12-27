<picture>
  <source media="(prefers-color-scheme: dark)" srcset="icons/logo-dark.svg">
  <img src="icons/logo.svg" alt="copi" height="64">
</picture>

A tiny color picker for Windows 11. Press Win+Shift+C, click anything on your screen and copy its color.

## Install

1. Download this folder.
2. Double-click `build.bat`. It uses the C# compiler that comes with Windows, puts copi on your desktop and starts it when you log in.

## Use

- Win+Shift+C or the tray icon: pick a color. The lens zooms in and outlines the exact pixel you get. Esc or right click cancels
- Copy color or Enter: copies the hex code
- Click the hex or rgb code: copies that one
- Right click the tray icon to quit

Win+Shift+C doesn't work while a program that runs as administrator is in front. Use the tray icon then.

## Test

`powershell -ExecutionPolicy Bypass -File test.ps1` presses the shortcut and picks a color on every monitor. Leave the keyboard alone while it runs.
