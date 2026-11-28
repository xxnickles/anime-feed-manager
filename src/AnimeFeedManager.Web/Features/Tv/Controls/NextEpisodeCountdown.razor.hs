-- Mirrors FirstRelease.NextExpected: one-hour due window, then the slot rolls a week ahead
init
  repeat while my isConnected
    set slot to Date.parse(my @datetime)
    if Date.now() >= (slot + 3600000)
      set slot to slot + 604800000
      make a Date from slot
      set my @datetime to it.toISOString()
    end
    set mins to Math.ceil((slot - Date.now()) / 60000)
    set label to the first <span.sr-only/> in me
    if mins <= 0
      add @hidden to the first <span[data-countdown]/> in me
      remove @hidden from the first <span[data-due]/> in me
      set label's textContent to 'Next episode due'
    else
      set d to Math.floor(mins / 1440)
      set h to Math.floor((mins mod 1440) / 60)
      set m to mins mod 60
      set unit to the first <span[data-unit=d]/> in me
      call unit.style.setProperty('--value', d)
      set unit to the first <span[data-unit=h]/> in me
      call unit.style.setProperty('--value', h)
      set unit to the first <span[data-unit=m]/> in me
      call unit.style.setProperty('--value', m)
      remove @hidden from the first <span[data-countdown]/> in me
      add @hidden to the first <span[data-due]/> in me
      set label's textContent to `Next episode in ${d}d ${h}h ${m}m`
    end
    wait 60s
  end
end
