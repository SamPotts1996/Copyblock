import type { RequestHandler } from "express";

export type Copyblock = {
    readonly page: RequestHandler;
    readonly asset: RequestHandler;
    readonly check: RequestHandler;
};

export declare function createCopyblock(): Copyblock;
