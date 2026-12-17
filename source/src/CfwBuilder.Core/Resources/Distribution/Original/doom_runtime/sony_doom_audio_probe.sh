#!/bin/sh
# Audio diagnostics for DOOM — summary on normal launch; full inventory when requested.
# Developer: Lockness01

sony_doom_count_alsa_cards()
{
    _card_file="/proc/asound/cards"
    _count=0

    if [ ! -r "$_card_file" ]; then
        echo "unavailable"
        return 1
    fi

    while read -r _line; do
        case "$_line" in
            [0-9]*)
                _count=$((_count + 1))
                ;;
        esac
    done < "$_card_file"

    echo "$_count"
    return 0
}

sony_doom_log_audio_summary()
{
    _n=$(sony_doom_count_alsa_cards) || _n="unavailable"

    case "$_n" in
        unavailable)
            if [ -e /dev/dsp ] || [ -e /dev/snd/pcmC0D0p ]; then
                echo "SONY_AUDIO: device node present — playback not verified (set SONY_DOOM_AUDIO_DIAG=1 for inventory)"
                return 0
            fi

            echo "SONY_AUDIO: audio information unavailable (silent profile expected)"
            return 0
            ;;
        0)
            echo "SONY_AUDIO: no soundcards enumerated (silent profile expected)"
            return 0
            ;;
        *)
            echo "SONY_AUDIO: $_n soundcard(s) enumerated — output not verified (SONY_DOOM_AUDIO_DIAG=1 for inventory)"
            return 0
            ;;
    esac
}

sony_doom_log_audio_inventory()
{
    echo "SONY_AUDIO: inventory start"

    if [ -d /proc/asound ]; then
        echo "SONY_AUDIO: /proc/asound present"
        if [ -r /proc/asound/cards ]; then
            while read -r line; do
                echo "SONY_AUDIO: card $line"
            done < /proc/asound/cards
        else
            echo "SONY_AUDIO: /proc/asound/cards not readable"
        fi
    else
        echo "SONY_AUDIO: no /proc/asound"
    fi

    for node in /dev/dsp /dev/dsp0 /dev/mixer /dev/snd/pcmC0D0p; do
        if [ -e "$node" ]; then
            echo "SONY_AUDIO: device $node exists"
        fi
    done

    if [ -d /dev/snd ]; then
        for f in /dev/snd/*; do
            [ -e "$f" ] || continue
            echo "SONY_AUDIO: $f"
        done
    fi

    echo "SONY_AUDIO: inventory end"
}