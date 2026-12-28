@echo off
rem Mini Ring Boxing - try the intent keyboard control on the desktop (ASCII only on purpose).
rem
rem   run-keyboard.cmd                  intent control (default), gloves
rem   run-keyboard.cmd --wear none      bare fists (glove^|none^|knuckles^|katar^|gauntlet)
rem   run-keyboard.cmd --control classic   the old control, for comparison
rem
rem Keys (docs\INTENT_CONTROL.md):
rem   Arrows / WASD   move relative to the camera; face stays toward the opponent
rem   J / right click light attack (lead hand). Hold to wind up, release to throw
rem   K / left click  heavy attack (rear hand; kicks and elbows for styles that have them)
rem   direction + J/K side = hooks, back = uppercuts, forward = straights; close range = body
rem                   Pressing again brings out other techniques instead of the same one
rem                   With a weapon: J = quick forms, K = fast heavy forms, direction = way of the cut
rem   Space           no direction = guard
rem   direction+Space forward = slip/duck/weave, back = sway/step back, side = sidestep/roll/slip
rem                   (holding a weapon: Space also parries, and cancels the swing you started)
rem   Shift / L       step in the direction you move (press either key first); attack during it for a lunge
rem   G               grab / pick up
rem   R               restart the round
rem Gamepad (Xbox layout, intent mode):
rem   Left stick      move relative to camera (analogue)
rem   X / Y           light / heavy (hold then release to throw)
rem   A               evade / guard; B = step, RB = grab
rem   Right stick     orbit camera

setlocal
cd /d "%~dp0"
echo Keys: move = Arrows/WASD, light = J, heavy = K, evade = Space, step = Shift, restart = R
echo Pad: move = left stick, light = X, heavy = Y, evade = A, step = B, camera = right stick, restart = Start/Back
dotnet build games\MiniRing.Desktop -c Release -v q -nologo
if errorlevel 1 (
  echo Build failed.
  pause
  exit /b 1
)
dotnet run --project games\MiniRing.Desktop -c Release --no-build -- --control intent %*
endlocal
