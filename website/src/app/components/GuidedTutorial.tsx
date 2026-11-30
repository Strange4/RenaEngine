//Tutorial screen for the Replay viewer

"use client";
import {useCallback, useEffect, useId, useLayoutEffect, useRef, useState, type CSSProperties} from "react";
import styles from "./GuidedTutorial.module.css";

/* 
As explained in tutorialElements, the tutorial screen will highlight the control components and provide a small text description
the whole viewer will also get a semi-transparent dark overlay to make sure that the user focuses on the tutorial (dw there is a button to skip it and at each step there is an exit X)
the components alongside their respective text will be shown in some order I'll set up-- we can always change it up, I just picked a random one


So, the stuff above is what this component takes in. It is a reusable component btw.
- The first thing it will show is the first mockup asking the user if they wish to proceed with the tutorial
- Assuming that the user agrees: for each component (ie. tutorial step in the guided tutorial) we fetch the info of the concerned element (ex: are we presenting the speed controls now)
- The whole page gets a semi-transparent dark overlay BUT! we don't want the presented control to be affected, so we cut out some "hole" to keep it vibrant 
- An overlay highlight gets added to the specific replay control element
- We show the specific text that goes with it
*/


//Determine control element to highlight at a specific step in the guided tutorial-- name the elements to highlight (e.g. "play-pause")
//the step-back and step-forward have the same text descriptor, so we make a list of targets such that we can add both elements to link them to the forward-backwards presentation and give an highlight to both

export interface TutorialStep{
targets: string[]; //data-tutorial tags of the component(s)
text: string; //description of the component(s)
}

//what ReplayViewer passes in
interface GuidedTutorialProps{
    title: string; //the very first mockup has a "TUTORIAL" title
    description: string;
    steps: TutorialStep[]; //there will be a 1/4...2/4 marker to show the tutorial progression. Each covered replay control component makes it advance
}

//One tutorial screen gets shown at a time. Not all at once. We have the following
/*
"intro": that's the one where the user can decide to get an intro or skip it
"steps": for each replay component
"hidden": we hide the component if the user decides to skip the tutorial or presses X to exit
*/
type Status = "hidden" | "intro" | "steps";

interface Layout{
    rects: DOMRect[];
    viewportWidth: number;
    viewportHeight: number;
}

//From what I remember, we use pixels for sizes now. So here are some predefined constants for elements
const HIGHLIGHT_PADDING = 6; //that's the perimeter to replay control distance (see UI mockups to see what the highlight looks like)
const CARD_GAP = 12;
const CARD_WIDTH = 440;
const SCREEN_MARGIN= 8;
//if dynamic resizing we will need to find a way


//To apply the highlights we will need to sense where the target replay component is on the screen.
//if the target isn't there we skip
function measureTargets(targets: string[]): DOMRect[]{
    return targets.flatMap((name) =>{
        const element = document.querySelector(`[data-tutorial="${name}"]`); //the name of the element is the data-tutorial tag it got (ReplayControls.tsx)
        if (element){
            return [element.getBoundingClientRect()]; //returns list with the element's position
        }
        //no element found, return empty list
        return [];
    });
}

//The text card aka the description about the highlighted component goes right above it to make it UI-friendly and clean
function cardPosition({rects, viewportWidth, viewportHeight}: Layout): CSSProperties{
    const width= Math.min(CARD_WIDTH, viewportWidth -2 * SCREEN_MARGIN); //setting boundaries in case window is too small
    //if the targets aren't detected (returned empty list), place the card in the center to keep it generic enough without placing emphasis on current on screen replay components
    if (rects.length === 0){
        return {width, left: (viewportWidth - width) /2, top: viewportHeight /3};
    }

    //Determine the smallest size dimensions for the highlight box (that goes over the replay components)
    const left = Math.min(...rects.map((rect) => rect.left));
    const right = Math.max(...rects.map((rect)=> rect.right));
    const highlightsTop = Math.min(...rects.map((rect)=> rect.top)) - HIGHLIGHT_PADDING;
    const highlightsBottom = Math.max(...rects.map((rect)=> rect.bottom)) + HIGHLIGHT_PADDING;
    const centered = (left + right)/ 2 -width /2;
    const cardLeft = Math.min(Math.max(centered, SCREEN_MARGIN), viewportWidth - width - SCREEN_MARGIN);

    //if there is room above the highlight we can safely place the card descriptor
    const roomAbove = highlightsTop > viewportHeight /3;
    if (roomAbove){
        return {width, left: cardLeft, bottom: viewportHeight - highlightsTop + CARD_GAP};
    }
    return {width, left: cardLeft, top: highlightsBottom + CARD_GAP};
}


//TUTORIAL COMPONENT-------------------------------------------------------------------

export default function GuidedTutorial({title, description, steps}: GuidedTutorialProps){
    //status indicates the screen that's showing: intro, components steps, nothing
    const [status, setStatus] = useState<Status>("intro"); //intro is our first tutorial screen
    const [index, setIndex] = useState(0); //if component screen, which step # are we at
    const [layout, setLayout] = useState<Layout | null>(null);
    const nextButtonRef = useRef<HTMLButtonElement>(null); //keeps track of which card is next/ which component are we describing next

    //SVG and labels get refered by ID
    const reactId = useId().replace(/[^a-zA-Z0-9-]/g, ""); //making sure that the id gotten from useId is a valid format
    const maskId = `holes-${reactId}`;
    const titleId = `title-${reactId}`;
    const textId = `text-${reactId}`;
    const step = steps.at(index);


    //Measuring highlighed elements (using helper function)
    useLayoutEffect(()=>{
        if (status !== "steps" || !step){
            return;
        }
        //measure and save in its state
        const update = () =>
            setLayout({
                rects: measureTargets(step.targets),
                viewportWidth: window.innerWidth,
                viewportHeight: window.innerHeight,
            });
            update(); //measures
            window.addEventListener("resize", update); //if the window gets resized, we measure again
            
            //the ResizeObserver is only used if available
            const observer = typeof ResizeObserver === "undefined" ? null: new ResizeObserver(update);
            observer?.observe(document.body);

            return() =>{
                window.removeEventListener("resize", update);
                observer?.disconnect();
            };
    }, [status,step]); //we remeasure whenever the shown screen changes (status) or if we are showing a new replay component (step)


    //If the user skips the tutorial or we exit X
    const close = useCallback(()=> setStatus("hidden"), []);
    //the card of the specific tutorial step describing the nth replay component is shown only once targets are measured, else null
    const stepCardShown = status==="steps" && layout !== null;
    useEffect(()=>{
        if (stepCardShown) nextButtonRef.current?.focus();
    }, [stepCardShown, index]);

    if (status === "hidden") return null; //no tutorial screen to show if user skips it or closed it

    //NEXT AND BACK BUTTONS help the user navigate between the card steps --> showing the nth replay components
    //so the user can go back and review the description of a replay component they just saw 

    const isFirst = index===0; //there is no BACK button on the very first step card...you can't go back to the intro screen
    const isLast = index===steps.length-1;

    //User selects "Start Tutorial"
    const start= ()=>{
        setIndex(0);
        setStatus("steps");
    };

    //User selects the BACK button at a specific step ---> the user gets brought back to the previous card step showing the previous replay component intro
    const back = ()=> setIndex((current)=> Math.max(current -1, 0));
    //User selects NEXT button: if we are at the last tutorial card then we are done, else show next tutorial step
    const next = () => (isLast ? close(): setIndex((current) => current+1));
    //apply holes in dark overlay if needed
    const rects = status==="steps" && layout ? layout.rects :[]; //what elements we cut out and box in. If "intro" we have nothing to cut out-- this way the dark overlays covers everything

    
    return(
        <div className={styles.GuidedTutorial}>
            {/* The dark overlay with holes cutout to keep the replay components bright for highlights
            using an SVG because a simple div cannot have multiple holes--- we will have multiple holes for components such as the Backwards and Forwards*/}
            <svg className={styles.overlay} aria-hidden="true">
                <defs>
                    <mask id={maskId}>
                        {/* white = keep the dark overlay at that spot
                        black = cut overlay. At the very start we have white (full overlay cover with no holes)*/}
                        <rect width="100%" height="100%" fill= "white" />
                        {/* cutouts for each replay component--> filled in "black"*/}
                        {rects.map((rect,i) => (
                            <rect
                                key = {i}
                                x= {rect.left - HIGHLIGHT_PADDING}
                                y={rect.top - HIGHLIGHT_PADDING}
                                width={rect.width + 2 *HIGHLIGHT_PADDING}
                                height={rect.height +2*HIGHLIGHT_PADDING}
                                rx="8" //rounded corners
                                fill="black" //for the holes
                            />
                        ))}
                            
                    </mask>
                </defs>
                <rect width="100%" height="100%" className={styles.shade} mask={`url(#${maskId})`} />
            </svg>

            {/* the highlight thing that goes over replay components*/}
            {rects.map((rect,i) => (
                <div
                key= {i}
                className = {styles.highlight}
                data-testid="highlight" //to help the tests find the highlight boxes
                aria-hidden="true"
                style={{
                    left: rect.left - HIGHLIGHT_PADDING,
                    top: rect.top - HIGHLIGHT_PADDING,
                    width: rect.width + 2* HIGHLIGHT_PADDING,
                    height: rect.height + 2*HIGHLIGHT_PADDING,
                }}
                />
            ))}

            {status === "intro" ? (
                //intro card
                <div className={`${styles.card} ${styles.intro}`} role="dialog" aria-modal="true" aria-labelledby={titleId}>
                    <h2 id={titleId} className={styles.title}> {title} </h2>
                    <p className={styles.description}>{description}</p>
                    <div className={styles.buttons}>
                        <button type="button" className={styles.button} onClick={start}> Start tutorial </button>
                        <button type="button" className={styles.button} onClick={close}> Skip tutorial </button>
                    </div>

                </div>
                    
                ): (
                    //step card (one card per replay component presentation)
                    step && layout && (
                        <div
                        className={`${styles.card} ${styles.step}`}
                        role="dialog"
                        aria-modal="true"
                        aria-label={title}
                        aria-describedby={textId}
                        style={cardPosition(layout)}
                        >
                        <button type="button" className={styles.close} aria-label="Close" onClick={close}> X </button>
                        <p id={textId} className={styles.text}>{step.text}</p>
                        <div className={styles.buttons}>
                            <button type="button" className={styles.button} onClick={back} disabled={isFirst}> Back </button>
                            <span className={styles.progress}> {index+1} / {steps.length} </span>
                            <button type="button" className={styles.button} onClick={next} ref={nextButtonRef}>{isLast ? "Done" : "Next"} </button>

                        </div>
                    </div>
                    )
                )}
        </div>
    );
}
