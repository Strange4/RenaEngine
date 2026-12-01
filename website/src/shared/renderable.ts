// AI contribution: Below 50% AI-generated
//This file is essential for the rendering of real game data (fits any GENERIC game)
//defines the shared interfaces from the game server (no hardcoded display rendering)-- it's the shared communication between the game server and the liveviewer

//precondition (game server's): sends data in a format (json tbd)
//postcondition (viewer): reads data and renders


/*
Renderable types
Describes what a renderable is (the map/game texture, a game object, a decoration).
The type does NOT decide the draw order: every renderable is drawn in a single container,
ordered by its layer (zIndex). Renderables on the same layer are drawn in the order they
were added (Painter's Algorithm), so a later one appears on top.
*/
export enum RenderableType{
    MAP="MAP",
    OBJECT="OBJECT",
    DECORATION="DECORATION",
}

//Generic renderable- the game object contains a unique id (to track what sprites belong to what game *could also have this in the url tbd)
//any renderable change should lookup the id!!! (for proper game linking)
export interface GameRenderable{
    id: string; 
    position: [number, number]; // [x,y] position of the object in the game world
    assetPath:string; 
    size:[number, number]; //how big the object is tile-wise [width, height]
    rotation?: number; //in degrees, clockwise, 0, 90, 180, 270 clockwise around the 'position' tile
    type:RenderableType; 
    layer:number; //zIndex deciding the draw order of all renderables, whatever their type: higher layers draw on top
    removed?: boolean; //optional, might need this for games like Battleship where elements get removed
}


/*
Renderable changes
*we consider this for one clock tick
For efficiency, change what needs to be and keep the rest as is => use a list of renderables that just got changed. If the id of that renderable is new, create the sprite. If the id is existing, update the sprite associated to the id
List of changes/actions is sent by the game server
*/
export interface RenderableChange{
    index: number; //position of the action change (keep a sequence of changes-- helps us jump to moments backwards, forwards etc)
    changes: GameRenderable[]; //list of changed renderables, each has a unique id
}

/*
Viewer rendering setup calculated from the map and browser layout (no actions)
*/
export interface ViewerSetup{
    tileSize: number; //pixels per game tile, calculated by the viewer
    resolution: [number,number]; //pixel resolution calculated from the browser layout
}