import test from 'node:test';
import assert from 'node:assert/strict';
import { OneEuroFilter, PoseSmoother, computeCoverMapping } from '../../LentSoft.Web/wwwroot/js/ar/face-pose-math.js';

function gaussianNoise(seed) {
    // Generador determinístico Box-Muller para pruebas reproducibles
    let s = seed;
    const nextRand = () => {
        s = (s * 1664525 + 1013904223) % 4294967296;
        return Math.max(1e-7, s / 4294967296);
    };
    return () => {
        const u1 = nextRand();
        const u2 = nextRand();
        return Math.sqrt(-2 * Math.log(u1)) * Math.cos(2 * Math.PI * u2);
    };
}

function stddev(arr) {
    const mean = arr.reduce((a, b) => a + b, 0) / arr.length;
    const variance = arr.reduce((a, b) => a + (b - mean) ** 2, 0) / arr.length;
    return Math.sqrt(variance);
}

test('OneEuroFilter reduce desviación estándar >= 70% con ruido gaussiano en pose fija', () => {
    const randn = gaussianNoise(12345);
    const filter = new OneEuroFilter({ minCutoff: 0.45, beta: 0.015, dCutoff: 0.8, deadband: 0.75 });
    const inputs = [];
    const outputs = [];

    for (let i = 0; i < 180; i++) {
        const ts = i * 33.33; // ~30 FPS
        const noisy = 320 + randn() * 2.5;
        inputs.push(noisy);
        outputs.push(filter.filter(noisy, ts));
    }

    const inStd = stddev(inputs.slice(20));
    const outStd = stddev(outputs.slice(20));
    const reduction = 1 - (outStd / inStd);

    assert.ok(reduction >= 0.70, `Reducción esperada >= 70%, obtenida ${(reduction * 100).toFixed(1)}%`);
});

test('OneEuroFilter responde a movimiento rápido con retraso menor a 100 ms', () => {
    const filter = new OneEuroFilter({ minCutoff: 0.45, beta: 0.015, dCutoff: 0.8, deadband: 0.5 });

    // Estabilizar en 100 durante 300 ms
    for (let t = 0; t <= 300; t += 16.67) {
        filter.filter(100, t);
    }

    // Movimiento rápido de +200 px a lo largo de 100 ms
    let lastVal = 100;
    for (let t = 316.67; t <= 416.67; t += 16.67) {
        lastVal = filter.filter(300, t);
    }

    // En <= 100 ms debe haber recorrido al menos 85% del salto (sin quedarse retrasado)
    assert.ok(lastVal >= 270, `Se esperaba >= 270 px en <100 ms, obtenido ${lastVal.toFixed(1)}`);
});

test('PoseSmoother mantiene pose sin salto tras pérdida de 200 ms y desvanece tras 1 s', () => {
    const smoother = new PoseSmoother({ graceMs: 300, fadeMs: 500 });

    const basePose = { midX: 300, midY: 220, width: 140, height: 60, angle: 0.05, yaw: 0, pitch: 0 };
    smoother.update(basePose, 1000);
    const tracked = smoother.update(basePose, 1033);
    assert.equal(tracked.visible, true);
    assert.equal(tracked.alpha, 1.0);

    // Pérdida de 200 ms (< graceMs 300 ms): mantiene alpha = 1.0 y misma posición sin salto
    const lost200 = smoother.update(null, 1233);
    assert.equal(lost200.visible, true);
    assert.equal(lost200.alpha, 1.0);
    assert.ok(Math.abs(lost200.midX - tracked.midX) < 0.01);

    // En mitad del fade (550 ms sin rostro): alpha decrece suavemente entre 0 y 1
    const lost550 = smoother.update(null, 1583);
    assert.equal(lost550.visible, true);
    assert.ok(lost550.alpha > 0 && lost550.alpha < 1, `Alpha esperado entre 0 y 1, fue ${lost550.alpha}`);

    // Pérdida de 1 segundo (1000 ms > graceMs + fadeMs): se desvanece completamente
    const lost1000 = smoother.update(null, 2033);
    assert.equal(lost1000.alpha, 0);
    assert.equal(lost1000.visible, false);
});

test('computeCoverMapping alinea relación de aspecto correctamente', () => {
    const map = computeCoverMapping(640, 480, 320, 320);
    assert.ok(Math.abs(map.drawHeight - 320) < 0.01);
    assert.ok(map.drawWidth > 320);
    assert.ok(map.offsetX < 0);
});
