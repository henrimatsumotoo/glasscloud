"""Original two-channel score for the seven-bar GlassCloud study."""
from pathlib import Path
import wave
import numpy as np

out = Path(__file__).resolve().parent
sr = 48000
beat = sr // 2
N = beat * 28
mix = np.zeros((N, 2))
rng = np.random.default_rng(142)
tau = 2*np.pi

def place(a, at, pan=0):
    idx = (np.arange(a.size) + at) % N
    mix[idx] += a[:, None] * np.sqrt([1-pan,1+pan])

def tone(note, length, amp, decay, at, pan=0, bass=False):
    t = np.arange(int(sr*length))/sr
    ph = tau*440*2**((note-69)/12)*t
    env = (1-np.exp(-t*(135 if bass else 58)))*np.exp(-decay*t)*np.minimum(1,(length-t)*14)
    harmonics = np.sin(ph)+.21*np.sin(ph*2.001)+.10*np.sin(3*ph)*np.exp(-7*t)
    place(amp*env*harmonics, at, pan)

chords = [[50,57,60,65,69],[43,55,59,64,69],[48,55,59,64,67],[45,55,60,64,71],
          [41,53,57,60,64],[40,55,59,62,67],[45,55,61,64,70]]
for bar, notes in enumerate(chords):
    start=bar*4*beat
    for i,note in enumerate(notes[1:]):
        for step,gain in [(0,1),(1.5,.52),(2.75,.43)]:
            tone(note,1.16,.055*gain,3.2,start+int(step*beat)+i*280,(i-1.5)*.35)
    for step,offset in [(0,0),(1.52,7),(2,0),(3.5,12)]:
        tone(notes[0]-12,.41,.16,3,start+int(step*beat),bass=True) if not offset else tone(notes[0]-12+offset,.21,.12,6,start+int(step*beat),bass=True)
    for j,k in enumerate([3,4,2,3]):
        pos = start+int([.5,1.25,2.5,3.25][j]*beat)
        tone(notes[k]+12,.44,.057,9,pos,.4*(-1)**j)
        tone(notes[k]+12,.37,.015,10,pos+18000,-.5*(-1)**j)

for b in range(28):
    t=np.arange(14400)/sr
    place((.58 if b%4==0 else .44)*np.sin(tau*(48*t+2.4*(1-np.exp(-52*t))))*np.exp(-17*t),b*beat)
    noise=np.diff(rng.standard_normal(t.size+1))
    place(noise*.027*np.exp(-52*t),b*beat+beat//2,(-1)**b*.38)
    if b%2: place((noise*.044+.07*np.sin(tau*201*t))*np.exp(-27*t),b*beat)

# Measure pulse spacing and bar phase on the music before placing the interaction sounds.
power = np.mean(mix.mean(axis=1).reshape(-1,240)**2,axis=1)
corr=np.correlate(power-power.mean(),power-power.mean(),'full')[len(power)-1:]
stride=90+np.argmax(corr[90:111])
pulses=power.reshape(-1,stride)
bar=np.argmax(pulses[:,:8].sum(1).reshape(-1,4).mean(0))
assert stride==100 and bar==0
print(f'{12000/stride} BPM, first downbeat {bar}, {len(pulses)} beats')
for b in [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,23.35,23.7,24,24.3,25,26,27]:
    t=np.arange(6100)/sr
    f=1320 if b in [2,16,26] else (640 if b in [9,13,18] else 950)
    click=(.11*np.sin(tau*f*t)+.035*rng.standard_normal(len(t)))*np.exp(-175*t)*(1-np.exp(-1300*t))
    if b in [2,16,26]: click+=.065*np.sin(tau*1320*t)*np.exp(-25*t)*(1-np.exp(-650*t))
    peak=np.argmax(abs(click))
    place(click,int(round(b*stride*240))-peak)
data=(np.tanh(mix*1.45)*30900).astype('<i2')
with wave.open(str(out/'score.wav'),'wb') as wav:
    wav.setparams((2,2,sr,0,'NONE',''))
    wav.writeframes(data.tobytes())