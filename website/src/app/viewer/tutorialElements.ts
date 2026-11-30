//Highlights overlays that go over the replay components (now tagged with data-tutorial)
//also for the texts that describe each respective component. There is an order in the traversal of the elements and 
//each element needs to link to its specific text description

import type {TutorialStep} from "@/app/components/GuidedTutorial";

//target is data-tutorial tag name for the specific replay component
//the step is the nth card/ description provided for the nth shown replay component (I pick a random order to shown them in-- can change it if needed)
//Link up each component (or component pair) to its respective text description (that will get displayed on the card)
export const REPLAY_TUTORIAL_STEPS: TutorialStep[] = [
    {
        targets: ["step-back", "step-forward"],
        text: "Use the following control(s) to speed up or backtrack by one frame",
    },
    {
        targets: ["go-to-start", "go-to-end"],
        text: "Use the following control(s) to jump to the very start or the very end of the game playback",
    },
    {
        targets:["play-pause"],
        text:"Use the following control to Pause or Play the game playback",
    },
    {
        targets:["speed"],
        text:"Use the following control to set the speed of the game playback",
    },
];