package org.libsdl.app;

// Activity game: SDL mengurus layar dan input, isi loop dijalankan dari C#
public class FlancerActivity extends SDLActivity {
    public static volatile Runnable game;

    @Override
    protected String[] getLibraries() {
        return new String[] { "SDL3" };
    }

    @Override
    protected void main() {
        Runnable r = game;
        if (r != null) r.run();
    }
}
