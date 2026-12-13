// AI contribution: No substantial AI-generated code
"use client";

import { useEffect, useRef, useState } from "react";
import { Application } from "pixi.js";
import { AssetLoader } from "@/app/viewer/assetLoader";
import { LiveViewRenderer } from "@/app/viewer/liveViewRenderer";
import { getSceneSource } from "@/app/viewer/sceneSource";
import { RecordedRenderableChangeSource } from "@/app/viewer/renderableChangeSource";
import { getInitialMap, getInitialViewerWidth, getResponsiveViewerSetup, createViewerResizeHandler, observeViewerResize } from "@/app/viewer/responsiveViewer";
import ReplayControls from "./ReplayControls";
import {Animator, ANIMATION_DURATION} from "@/app/viewer/animator"; //animations are needed or else it will be instant
import {PlaybackState, ReplayController, type ReplayStatus} from "@/app/viewer/replayController";
import { createRendererHandlers } from "@/app/viewer/renderableHandler";
import type { RenderableChange } from "@/shared/renderable";
import GuidedTutorial from "@/app/components/GuidedTutorial";
import {REPLAY_TUTORIAL_STEPS} from "@/app/viewer/tutorialElements";

//2.9.3-Message for the error states, it will be shown in the PixiJS canva area where the recording goes. The moment it fetches the recording, the message gets replaced by it.
//if not, the message stays in that area
export interface ReplayMessageState {
  state: "loading" | "not-found" | "error"; //3 defined states displayed (as detailled in issue#265)
  text: string;
}

interface ReplayViewerProps {
  gameId: string;
  recording?: RenderableChange[]; //saved recording of the game loaded from  server by ReplayLoader
  message?: ReplayMessageState | null; //state message shown in the PixiJS Canva area where the replay goes
  onLoadError?: ()=>void;//Added this case-- whenever there is no map, the replay cannot be drawn
}

const EMPTY_RECORDING: RenderableChange[] = []; // default value of recording if none provided. 

// Draws the initial scene, then plays back the recording through the ReplayController
export default function ReplayViewer({ gameId, recording = EMPTY_RECORDING, message= null, onLoadError }: ReplayViewerProps) {
  const containerRef = useRef<HTMLDivElement>(null);
  const [resolution, setResolution] = useState<[number, number] | null>(null);
  
  const [status, setStatus] = useState<ReplayStatus | null> (null);//controller's latest status (speed, position etc)---> show it to the user
  const controllerRef = useRef<ReplayController | null>(null); //control handlers can reach controller
  const onLoadErrorRef = useRef(onLoadError); //keeping the latest onLoadError in ref
  useEffect(()=> {
    onLoadErrorRef.current = onLoadError;
  });//replayloader makes a new callback every render-- lisitn it would redraw the whole replay each time

  useEffect(() => {
    const container = containerRef.current;
    if (!container) return;

    const app = new Application();
    let initialized = false;
    let resizeObserver: ResizeObserver | null = null;
    const unmount = new AbortController();
    let controller: ReplayController | null = null;

    //implement animator for smooth movements (this way we get a PixiJS ticker involved in the animation duration and stuff doesn't instantly flash on the screen)
    const animator = new Animator();

    (async () => {
      // the first change of the recording is the initial scene (nothing is drawn without a recording)
      const changeSource = new RecordedRenderableChangeSource(recording);
      const scene = await getSceneSource(changeSource).getInitialScene();
      if (unmount.signal.aborted) return;

      // The initial map is used to determine the aspect ratio of the game and the tile size
      const map = getInitialMap(scene.renderables);

      const initialWidth = getInitialViewerWidth(container, scene.setup.resolution[0]);
      const setup = getResponsiveViewerSetup(map, initialWidth);
      setResolution(setup.resolution);
      const renderer = new LiveViewRenderer(new AssetLoader(), setup, animator); //passing in the animator to the renderer for playback viewer animations

      await app.init({
        width: setup.resolution[0],
        height: setup.resolution[1],
        background: "#1f2937",
        antialias: true,
      });
      initialized = true;

      if (unmount.signal.aborted) {
        app.destroy(true, { children: true });
        return;
      }
      container.appendChild(app.canvas);
      //since we have animations added now, we also need the pixijs ticker (they come together)
      app.ticker.add((ticker) => animator.tick(ticker.deltaMS)); //deltaMS is the difference between frames in milliseconds (it's a built in Pixi thing)
      renderer.addContainerToStage(app.stage);
      await renderer.renderScene(scene.renderables, unmount.signal);
      if (unmount.signal.aborted) return;

      // resize the viewer when the container width changes
      const resize = createViewerResizeHandler(
        map,
        renderer,
        app,
        setResolution,
        () => unmount.signal.aborted,
      );

      resizeObserver = observeViewerResize(container, resize);

      //Adding missing code fix below for the speed selector to work. we are creating the controller here
      controller = new ReplayController(
        createRendererHandlers(renderer, unmount.signal), changeSource.getAllChanges().slice(1), scene.renderables,
      );
      controllerRef.current = controller;

      //show the status
      setStatus(controller.getStatus());
      controller.onStatusChange(setStatus);
    })().catch((e) => {
      console.error("Failed to load the replay", e);
      //Lets the replayloader know that we can show an error message, skip if closed page
      if (!unmount.signal.aborted) onLoadErrorRef.current?.();
    });

    return () => {
      unmount.abort();
      resizeObserver?.disconnect();
      controller?.dispose(); //dispose removes the status listener
      controllerRef.current = null;
      if (initialized) app.destroy(true, { children: true });
    };
  }, [gameId, recording]);

  return (
    <>
    <div className="replay-viewer" data-testid="replay-viewer">
      {/* PixiJS canva area: data-empty gives it a placeholder size, the error message state is in the middle of this zone
      when the scene gets drawn and gets its true size, it gets readjusted and the error messages gives the space to the recording replay */}
      <div
        ref={containerRef}
        className="live-viewer-canvas"
        style={resolution ? { height: `${resolution[1]}px` } : undefined}
        data-empty={resolution ? undefined: true}
        data-testid="replay-canvas"
      >
        {/*separate canva such that PixiJS and React don't add/remove elements from the same thing*/}
      <div ref={containerRef} className="replay-canvas-mount"/>
      {message && (
        <p
        className="replay-message"
        data-state={message.state}
        data-testid="replay-message"
        role={message.state === "loading" ? "status" :"alert"}
        >
          {message.text}
        </p>
      )}
      </div>
      <ReplayControls 
//connect the controls
      playing={status?.state === PlaybackState.PLAYING}
      speed={status?.speed}
      onPlay={() => controllerRef.current?.play()}
      onPause={() => controllerRef.current?.pause()}
      onStepForward={() => {
        controllerRef.current?.stepForward().catch((e) => console.error("Failed to step forward", e));
      }}
      canStepForward={status !== null && status.state !== PlaybackState.ENDED}
      onStepBackward={() => {
        controllerRef.current?.stepBackward().catch((e) => console.error("Failed to step backward", e));
      }}
      canStepBackward={status !== null && status.position > 0}
      onGoToStart={() => {
        controllerRef.current?.goToStart().catch((e) => console.error("Failed to go to start", e));
      }}
      canGoToStart={status !== null && status.position > 0}
      onGoToEnd={() => {
        controllerRef.current?.goToEnd().catch((e) => console.error("Failed to go to end", e));
      }}
      canGoToEnd={status !== null && status.state !== PlaybackState.ENDED}
      // nothing left to play at the end, and nothing to play at all if the recording is empty
      canPlay={status !== null && status.state !== PlaybackState.ENDED}
      onSpeedChange={(speed) => controllerRef.current?.setSpeed(speed)}
      //status stays null until a recording is drawn--> we keep the playback controls DISABLED (and greyed out for UI)
      canChangeSpeed={status !== null}
      />
      </div>
      {/* Provides the user with a Guided Tutorial on how to use the playback replay viewer control components */}
      <GuidedTutorial
        title="TUTORIAL"
        description="How to use the game playback controls"
        steps={REPLAY_TUTORIAL_STEPS}
      />
    </>
  );
}
