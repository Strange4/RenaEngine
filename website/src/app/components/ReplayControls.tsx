// AI contribution: No substantial AI-generated code
"use client";

import { ChevronRight, Pause, Play, RotateCcw, RotateCw, SkipBack, SkipForward } from "lucide-react";
import { PLAYBACK_SPEEDS } from "../viewer/replayController";
import {useEffect, useRef, useState} from "react";

//ADDED CHANGES FOR 2.9.3: when no recording, speed controls are disabled

interface ReplayControlsProps {
  playing?: boolean;
  speed?: number; //default is 1x
  canPlay?: boolean; //false disables play, e.g. at the end of the recording
  canStepForward?: boolean; //false disables step forward, e.g. at the end of the recording
  canStepBackward?: boolean; //false disables step back, e.g. at the start of the recording
  canGoToStart?: boolean; //false disables go to start, e.g. already at the start of the recording
  canGoToEnd?: boolean; //false disables go to end, e.g. already at the end of the recording
  canChangeSpeed?: boolean; //false disables the speed menu
  onPlay?: () => void;
  onPause?: () => void;
  onStepBackward?: () => void;
  onStepForward?: () => void;
  onGoToStart?: () => void;
  onGoToEnd?: () => void;
  onSpeedChange?: (speed: number) => void;
}

// the 1 in the middle of the step arrows
const stepNumber = (
  <text x="12" y="15.5" textAnchor="middle" fontSize="9" fontWeight="bold" stroke="none" fill="currentColor">
    1
  </text>
);

//format the speed such that it has the "x" after the number, like 2x speed
const formatSpeed = (speed: number) => `${speed}x`;

//Speed selector is a dropdown menu containing the speed #x and the options
interface SpeedMenuItem{
  speed: number;
  disabled?: boolean;
  onSpeedChange?: (speed: number) => void;
}

//the speed menu has a triangle pointer just like on Youtube that points to the options
//Returns the whole speed menu dropdown component with the options list and the triangle chevron
function SpeedMenuDropdown({speed, disabled=false, onSpeedChange}: SpeedMenuItem){

  const [open, setOpen] = useState(false);
  const menuRef = useRef<HTMLDivElement>(null); //menu gets wrapped

  //if the menu is open, you can click anywhere on the screen to close it
  useEffect(()=>{
    if (!open){
      return;
    }
    const closeOnClickOutside = (event: MouseEvent) => {
      if (!menuRef.current?.contains(event.target as Node)) {
        setOpen(false);
      }
    };
    document.addEventListener("mousedown", closeOnClickOutside);
    return()=>{
      document.removeEventListener("mousedown", closeOnClickOutside);
    };
  }, [open]);


  //chosen speed will be made evident
  const chooseSpeed = (choice: number) => {
    setOpen(false);
    onSpeedChange?.(choice);
  };


//whole speed menu dropdown gets returned as suggested above
// TUTORIAL SCREEN: data-tutorial marks each element such that the text box matches on the display
  return(
    <div className="replay-speed" ref={menuRef} data-tutorial="speed">
      <button type="button" className="replay-speed-button" aria-label={`Speed ${formatSpeed(speed)}`} aria-haspopup="menu" aria-expanded = {open} title="Playback speed" disabled={disabled}
      onClick={()=> setOpen((wasOpen) => !wasOpen)}>

        Speed {formatSpeed(speed)}
        {/* Right next to 1x there is a triangle that point right, but when menu is selected it points down to show options */}
        <ChevronRight aria-hidden="true" className={open ? "replay-speed-arrow open": "replay-speed-arrow"} />

      </button>

      {/* options menu list when open menu IF IT'S NOT DISABLED*/}
      {open && !disabled && (
        <div className="replay-speed-menu" role="menu" aria-label="Playback speed">

          {PLAYBACK_SPEEDS.map((choice) =>(
            <button key={choice} type="button" role="menuitemradio" aria-checked={choice === speed} onClick={()=> chooseSpeed(choice)}>
              {formatSpeed(choice)}
            </button>
          ))}


        </div>
      )}
    </div>
  );
}


export default function ReplayControls({
  playing = false,
  speed = 1,
  canPlay = true,
  canStepForward = true,
  canStepBackward = true,
  canGoToStart = true,
  canGoToEnd = true,
  canChangeSpeed = true,
  onPlay,
  onPause,
  onStepBackward,
  onStepForward,
  onGoToStart,
  onGoToEnd,
  onSpeedChange,
}: ReplayControlsProps) {
  //Giving play an pause the same data-tutorial tag since the element stays in the same spot regardless of play or pause symbols
  return (
    <div className="replay-controls" role="toolbar" aria-label="Replay controls">
      <button type="button" aria-label="Step back" title="Step back" onClick={onStepBackward} data-tutorial="step-back" disabled={!canStepBackward}>
        <RotateCcw aria-hidden="true">{stepNumber}</RotateCcw>
      </button>
      <button type="button" aria-label="Go to start" title="Go to start" onClick={onGoToStart} data-tutorial="go-to-start" disabled={!canGoToStart}>
        <SkipBack aria-hidden="true" fill="currentColor" />
      </button>
      {playing ? (
        <button type="button" className="replay-play replay-pause" aria-label="Pause" title="Pause" onClick={onPause} data-tutorial="play-pause">
          <Pause aria-hidden="true" fill="currentColor" />
        </button>
      ) : (
        <button type="button" className="replay-play" aria-label="Play" title="Play" onClick={onPlay} data-tutorial="play-pause" disabled={!canPlay}>
          <Play aria-hidden="true" fill="currentColor" />
        </button>
      )}
      <button type="button" aria-label="Go to end" title="Go to end" onClick={onGoToEnd} data-tutorial="go-to-end" disabled={!canGoToEnd}>
        <SkipForward aria-hidden="true" fill="currentColor" />
      </button>
      <button type="button" aria-label="Step forward" title="Step forward" onClick={onStepForward} data-tutorial="step-forward" disabled={!canStepForward}>
        <RotateCw aria-hidden="true">{stepNumber}</RotateCw>
      </button>
      <SpeedMenuDropdown speed={speed} disabled={!canChangeSpeed} onSpeedChange = {onSpeedChange} />
    </div>
  );
}
