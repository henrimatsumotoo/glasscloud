"""Build the mirrored display from the extracted stereo track at 60 fps."""
from pathlib import Path
import json
import wave
import numpy as np

out = Path(__file__).resolve().parents[2] / 'artifacts' / 'Cristal'
with wave.open(str(out/'song.wav')) as f:
    assert f.getframerate() == 48000 and f.getnchannels() == 2
    x = np.frombuffer(f.readframes(f.getnframes()),dtype='<i2').reshape(-1,2).mean(axis=1)/32768
frames = round(len(x)/800)
assert frames == 1552, 'Use o recorte de 25,86 s de apolicces.mp3'
edges = np.maximum.accumulate(np.geomspace(3,1460,33).astype(int)-np.arange(33))+np.arange(33)
win = np.hanning(4096)
padded = np.pad(x,2048)
data = np.zeros((frames,32))
for frame in range(frames):
    fft = abs(np.fft.rfft(win*padded[frame*800:frame*800+4096]))
    data[frame] = [np.linalg.norm(fft[i:j]) for i,j in zip(edges,edges[1:])]
data = np.clip(data/np.percentile(data,97,axis=0),0,1.18)**.74
for frame in range(1,frames):
    data[frame] = np.maximum(data[frame],data[frame-1]*.85)
(out/'levels.json').write_text(json.dumps(data.round(3).tolist()))
print(frames,'frames,',len(x)/48000,'s')
