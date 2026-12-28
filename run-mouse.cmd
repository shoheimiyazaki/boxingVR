@echo off
rem Mini Ring Boxing - try the mouse control on the desktop (ASCII only on purpose).
rem Third-person camera right behind your fighter; the pointer is captured during a match (Escape leaves the match).
rem
rem   run-mouse.cmd                  open Game Select, then play with the mouse
rem   run-mouse.cmd --quick          gloves, straight into a match (--wear none = bare fists)
rem
rem Both (docs\INTENT_CONTROL.md):
rem   WASD / Arrows   move relative to the camera
rem   Mouse           turn the camera (stops while a button is held); middle button = back behind you; wheel = zoom
rem   Shift           step in the direction you move (press either key first)
rem   Space           guard; Space + direction = evade
rem   R               restart the round
rem With a weapon:
rem   Hold left + move the mouse    wind up on that side (up = overhead); release = cut to the other side
rem   Left click without moving     thrust
rem   Hold right + move the mouse   parry on that side (up = overhead); no movement = front guard
rem Bare hands / gloves:
rem   Left button     right hand: hold to wind up, release to throw
rem   Right button    left hand
rem   Space or a button + mouse   upper body: down = duck, down while walking back or up = sway, left / right = slip
rem                   (snaps softly to 8 directions and is nudged off the line of an incoming fist)

setlocal
cd /d "%~dp0"
echo Weapon: hold left + move = wind up, release = cut / hold right + move = parry
echo Fists: left button = right hand, right button = left hand, Space or a button + mouse = upper body
echo Camera = mouse, middle button = back behind you
echo Move = WASD, step = Shift, guard and evade = Space, restart = R, leave = Escape
dotnet build games\MiniRing.Desktop -c Release -v q -nologo
if errorlevel 1 (
  echo Build failed.
  pause
  exit /b 1
)
dotnet run --project games\MiniRing.Desktop -c Release --no-build -- --control mouse %*
endlocal
