// face-pose-math.js - Matemática pura de suavizado (One Euro Filter + deadband) y pose facial
// Sin dependencias del DOM; testeable directamente en Node.js y reutilizada por face-tracker-core.js

export function smoothingFactor(te, cutoff) {
    const r = 2 * Math.PI * cutoff * te;
    return r / (r + 1);
}

export function exponentialSmoothing(a, x, xPrev) {
    return a * x + (1 - a) * xPrev;
}

/**
 * One Euro Filter con zona muerta (deadband) para eliminar micro-vibraciones con cabeza quieta
 * manteniendo respuesta rápida (<100 ms) en movimientos rápidos.
 */
export class OneEuroFilter {
    constructor({ minCutoff = 0.45, beta = 0.015, dCutoff = 0.8, deadband = 0.0 } = {}) {
        this.minCutoff = minCutoff;
        this.beta = beta;
        this.dCutoff = dCutoff;
        this.deadband = deadband;
        this.xPrev = null;
        this.dxPrev = 0;
        this.tPrev = null;
    }

    reset() {
        this.xPrev = null;
        this.dxPrev = 0;
        this.tPrev = null;
    }

    filter(x, timestampMs) {
        if (this.tPrev === null || this.xPrev === null) {
            this.xPrev = x;
            this.dxPrev = 0;
            this.tPrev = timestampMs;
            return x;
        }

        const te = Math.max(0.001, Math.min(0.2, (timestampMs - this.tPrev) / 1000));
        this.tPrev = timestampMs;

        // Deadband adaptativo: si el cambio es menor que el umbral y la velocidad previa es baja, mantener
        const rawDelta = x - this.xPrev;
        const effectiveX = (this.deadband > 0 && Math.abs(rawDelta) < this.deadband && Math.abs(this.dxPrev) < this.deadband * 4)
            ? this.xPrev
            : x;

        const aD = smoothingFactor(te, this.dCutoff);
        const dx = (effectiveX - this.xPrev) / te;
        const dxHat = exponentialSmoothing(aD, dx, this.dxPrev);

        const cutoff = this.minCutoff + this.beta * Math.abs(dxHat);
        const a = smoothingFactor(te, cutoff);
        const xHat = exponentialSmoothing(a, effectiveX, this.xPrev);

        this.xPrev = xHat;
        this.dxPrev = dxHat;
        return xHat;
    }
}

/**
 * Suavizador de pose completa (posición, tamaño, ángulos) + tolerancia a pérdida momentánea.
 */
export class PoseSmoother {
    constructor({
        graceMs = 300,
        fadeMs = 500,
        posMinCutoff = 0.45,
        posBeta = 0.015,
        posDeadband = 0.75,
        sizeDeadband = 0.9,
        angleMinCutoff = 0.45,
        angleBeta = 0.015,
        angleDeadband = 0.01
    } = {}) {
        this.graceMs = graceMs;
        this.fadeMs = fadeMs;
        this.filters = {
            midX: new OneEuroFilter({ minCutoff: posMinCutoff, beta: posBeta, deadband: posDeadband }),
            midY: new OneEuroFilter({ minCutoff: posMinCutoff, beta: posBeta, deadband: posDeadband }),
            width: new OneEuroFilter({ minCutoff: posMinCutoff, beta: posBeta, deadband: sizeDeadband }),
            height: new OneEuroFilter({ minCutoff: posMinCutoff, beta: posBeta, deadband: sizeDeadband }),
            angle: new OneEuroFilter({ minCutoff: angleMinCutoff, beta: angleBeta, deadband: angleDeadband }),
            yaw: new OneEuroFilter({ minCutoff: angleMinCutoff, beta: angleBeta, deadband: angleDeadband }),
            pitch: new OneEuroFilter({ minCutoff: angleMinCutoff, beta: angleBeta, deadband: angleDeadband })
        };

        this.lastValidPose = null;
        this.lastSeenTimestamp = null;
        this.lastUnwrappedAngle = null;
        this.outputPose = {
            midX: 0,
            midY: 0,
            width: 0,
            height: 0,
            angle: 0,
            yaw: 0,
            pitch: 0,
            alpha: 0,
            visible: false,
            isTracking: false
        };
    }

    reset() {
        Object.values(this.filters).forEach((f) => f.reset());
        this.lastValidPose = null;
        this.lastSeenTimestamp = null;
        this.lastUnwrappedAngle = null;
        this.outputPose.visible = false;
        this.outputPose.alpha = 0;
        this.outputPose.isTracking = false;
    }

    _unwrapAngle(angle) {
        if (this.lastUnwrappedAngle === null) {
            this.lastUnwrappedAngle = angle;
            return angle;
        }
        let diff = angle - this.lastUnwrappedAngle;
        while (diff > Math.PI) diff -= 2 * Math.PI;
        while (diff < -Math.PI) diff += 2 * Math.PI;
        this.lastUnwrappedAngle += diff;
        return this.lastUnwrappedAngle;
    }

    /**
     * Actualiza el estado con una detección (o null si no hubo rostro) y devuelve el objeto reutilizable outputPose.
     */
    update(rawPose, timestampMs) {
        if (rawPose) {
            // Si estuvo perdido por completo (> graceMs + fadeMs), reiniciar filtros para reenganchar sin arrastre
            if (this.lastSeenTimestamp !== null && (timestampMs - this.lastSeenTimestamp) > (this.graceMs + this.fadeMs)) {
                this.reset();
            }

            const unwrappedAngle = this._unwrapAngle(rawPose.angle || 0);

            this.outputPose.midX = this.filters.midX.filter(rawPose.midX, timestampMs);
            this.outputPose.midY = this.filters.midY.filter(rawPose.midY, timestampMs);
            this.outputPose.width = this.filters.width.filter(rawPose.width, timestampMs);
            this.outputPose.height = this.filters.height.filter(rawPose.height, timestampMs);
            this.outputPose.angle = this.filters.angle.filter(unwrappedAngle, timestampMs);
            this.outputPose.yaw = this.filters.yaw.filter(rawPose.yaw || 0, timestampMs);
            this.outputPose.pitch = this.filters.pitch.filter(rawPose.pitch || 0, timestampMs);
            this.outputPose.alpha = 1.0;
            this.outputPose.visible = true;
            this.outputPose.isTracking = true;

            this.lastSeenTimestamp = timestampMs;
            this.lastValidPose = {
                midX: this.outputPose.midX,
                midY: this.outputPose.midY,
                width: this.outputPose.width,
                height: this.outputPose.height,
                angle: this.outputPose.angle,
                yaw: this.outputPose.yaw,
                pitch: this.outputPose.pitch
            };
            return this.outputPose;
        }

        // Sin rostro detectado en este frame
        if (this.lastValidPose === null || this.lastSeenTimestamp === null) {
            this.outputPose.visible = false;
            this.outputPose.alpha = 0;
            this.outputPose.isTracking = false;
            return this.outputPose;
        }

        const elapsedLost = Math.max(0, timestampMs - this.lastSeenTimestamp);
        let alpha = 0;
        if (elapsedLost <= this.graceMs) {
            alpha = 1.0;
        } else if (elapsedLost < this.graceMs + this.fadeMs) {
            alpha = 1.0 - (elapsedLost - this.graceMs) / this.fadeMs;
        } else {
            alpha = 0;
        }

        this.outputPose.midX = this.lastValidPose.midX;
        this.outputPose.midY = this.lastValidPose.midY;
        this.outputPose.width = this.lastValidPose.width;
        this.outputPose.height = this.lastValidPose.height;
        this.outputPose.angle = this.lastValidPose.angle;
        this.outputPose.yaw = this.lastValidPose.yaw;
        this.outputPose.pitch = this.lastValidPose.pitch;
        this.outputPose.alpha = alpha;
        this.outputPose.visible = alpha > 0.02;
        this.outputPose.isTracking = false;
        return this.outputPose;
    }
}

/**
 * Calcula el mapeo de coordenadas normalizadas [0..1] de video al área visible de un canvas con object-fit: cover.
 */
export function computeCoverMapping(videoWidth, videoHeight, viewWidth, viewHeight) {
    if (!videoWidth || !videoHeight || !viewWidth || !viewHeight) {
        return { scale: 1, offsetX: 0, offsetY: 0, drawWidth: viewWidth || 640, drawHeight: viewHeight || 480 };
    }
    const scale = Math.max(viewWidth / videoWidth, viewHeight / videoHeight);
    const drawWidth = videoWidth * scale;
    const drawHeight = videoHeight * scale;
    const offsetX = (viewWidth - drawWidth) / 2;
    const offsetY = (viewHeight - drawHeight) / 2;
    return { scale, offsetX, offsetY, drawWidth, drawHeight };
}

/**
 * Extrae una pose estable combinando múltiples landmarks (esquinas oculares, iris y puente nasal).
 */
export function extractStableFacePose(lm, mapping, aspectRatio, eyeScale) {
    if (!lm) return null;

    // Esquinas oculares (muy estables) + iris si están disponibles
    const lOuter = lm[33];
    const lInner = lm[133];
    const rOuter = lm[263];
    const rInner = lm[362];
    const noseBridge = lm[6] || lm[168];

    if (!lOuter || !lInner || !rOuter || !rInner) {
        return null;
    }

    const lIris = lm[468];
    const rIris = lm[473];

    const lxNorm = lIris ? (0.4 * lOuter.x + 0.3 * lInner.x + 0.3 * lIris.x) : (0.5 * (lOuter.x + lInner.x));
    const lyNorm = lIris ? (0.4 * lOuter.y + 0.3 * lInner.y + 0.3 * lIris.y) : (0.5 * (lOuter.y + lInner.y));
    const rxNorm = rIris ? (0.4 * rOuter.x + 0.3 * rInner.x + 0.3 * rIris.x) : (0.5 * (rOuter.x + rInner.x));
    const ryNorm = rIris ? (0.4 * rOuter.y + 0.3 * rInner.y + 0.3 * rIris.y) : (0.5 * (rOuter.y + rInner.y));

    const lx = lxNorm * mapping.drawWidth + mapping.offsetX;
    const ly = lyNorm * mapping.drawHeight + mapping.offsetY;
    const rx = rxNorm * mapping.drawWidth + mapping.offsetX;
    const ry = ryNorm * mapping.drawHeight + mapping.offsetY;

    const midX = noseBridge
        ? ((0.7 * ((lx + rx) * 0.5)) + (0.3 * (noseBridge.x * mapping.drawWidth + mapping.offsetX)))
        : ((lx + rx) * 0.5);
    const midY = noseBridge
        ? ((0.65 * ((ly + ry) * 0.5)) + (0.35 * (noseBridge.y * mapping.drawHeight + mapping.offsetY)))
        : ((ly + ry) * 0.5);

    const dx = rx - lx;
    const dy = ry - ly;
    const eyeDist = Math.sqrt(dx * dx + dy * dy);
    const angle = Math.atan2(dy, dx);

    const width = eyeDist * (eyeScale || 2.30);
    const height = width * (aspectRatio || 0.45);

    const dz = (rOuter.z || 0) - (lOuter.z || 0);
    const yaw = Math.atan2(dz, Math.max(0.02, Math.abs(rOuter.x - lOuter.x)));
    const pitch = noseBridge && lm[10]
        ? Math.atan2((noseBridge.z || 0) - (lm[10].z || 0), 0.16) * 0.45
        : 0;

    return { midX, midY, width, height, angle, yaw, pitch };
}
