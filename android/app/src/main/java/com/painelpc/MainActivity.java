package com.painelpc;

import android.app.Activity;
import android.content.SharedPreferences;
import android.graphics.Color;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.text.InputType;
import android.view.Gravity;
import android.view.View;
import android.view.WindowManager;
import android.webkit.WebResourceError;
import android.webkit.WebResourceRequest;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.Button;
import android.widget.EditText;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.TextView;

import java.net.DatagramPacket;
import java.net.DatagramSocket;
import java.net.InetAddress;

/** Tela cheia que mostra o painel servido pelo programa do PC. */
public class MainActivity extends Activity {
    private WebView web;
    private LinearLayout setup;
    private EditText ipField;
    private TextView msg;
    private SharedPreferences prefs;
    private final Handler ui = new Handler(Looper.getMainLooper());
    private boolean failed = false;

    @Override
    protected void onCreate(Bundle b) {
        super.onCreate(b);
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        if (Build.VERSION.SDK_INT >= 28) {
            WindowManager.LayoutParams lp = getWindow().getAttributes();
            lp.layoutInDisplayCutoutMode = WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES;
            getWindow().setAttributes(lp);
        }
        prefs = getSharedPreferences("painel", MODE_PRIVATE);

        FrameLayout root = new FrameLayout(this);
        root.setBackgroundColor(Color.BLACK);

        web = new WebView(this);
        web.setBackgroundColor(Color.BLACK);
        WebSettings s = web.getSettings();
        s.setJavaScriptEnabled(true);
        s.setDomStorageEnabled(true);
        web.setWebViewClient(new WebViewClient() {
            @Override
            public void onReceivedError(WebView v, WebResourceRequest r, WebResourceError e) {
                if (r.isForMainFrame()) {
                    failed = true;
                    showSetup("Sem conexão com " + saved() + ". Tentando de novo...");
                    ui.postDelayed(() -> connect(), 4000);
                }
            }
            @Override
            public void onPageFinished(WebView v, String url) {
                if (!failed) setup.setVisibility(View.GONE);
            }
        });
        web.setOnLongClickListener(v -> { showSetup("Toque em Conectar para mudar o endereço."); return true; });
        root.addView(web, new FrameLayout.LayoutParams(-1, -1));

        setup = buildSetup();
        root.addView(setup, new FrameLayout.LayoutParams(-1, -1));
        setContentView(root);

        if (saved().isEmpty()) {
            showSetup("Informe o IP do PC ou procure na rede.");
            discover();
        } else {
            showSetup("Conectando a " + saved() + "...");
            connect();
        }
    }

    private LinearLayout buildSetup() {
        LinearLayout l = new LinearLayout(this);
        l.setOrientation(LinearLayout.VERTICAL);
        l.setGravity(Gravity.CENTER);
        l.setBackgroundColor(Color.BLACK);
        l.setPadding(60, 20, 60, 20);

        TextView title = new TextView(this);
        title.setText("SENTRY HUD");
        title.setTextColor(Color.rgb(255, 42, 42));
        title.setTextSize(24);
        title.setGravity(Gravity.CENTER);
        l.addView(title);

        ipField = new EditText(this);
        ipField.setHint("IP do PC (ex.: 192.168.1.113)");
        ipField.setHintTextColor(Color.GRAY);
        ipField.setTextColor(Color.WHITE);
        ipField.setSingleLine(true);
        ipField.setInputType(InputType.TYPE_CLASS_TEXT);
        ipField.setText(saved());
        l.addView(ipField, new LinearLayout.LayoutParams(700, -2));

        LinearLayout row = new LinearLayout(this);
        row.setOrientation(LinearLayout.HORIZONTAL);
        row.setGravity(Gravity.CENTER);
        Button go = new Button(this);
        go.setText("Conectar");
        go.setOnClickListener(v -> {
            String a = ipField.getText().toString().trim();
            if (a.isEmpty()) return;
            prefs.edit().putString("addr", a).apply();
            failed = false;
            ui.removeCallbacksAndMessages(null);
            connect();
        });
        Button find = new Button(this);
        find.setText("Buscar PC na rede");
        find.setOnClickListener(v -> discover());
        row.addView(go);
        row.addView(find);
        l.addView(row);

        msg = new TextView(this);
        msg.setTextColor(Color.LTGRAY);
        msg.setGravity(Gravity.CENTER);
        l.addView(msg);
        return l;
    }

    private String saved() { return prefs.getString("addr", ""); }

    private void showSetup(String m) {
        msg.setText(m);
        setup.setVisibility(View.VISIBLE);
    }

    private void connect() {
        String a = saved();
        if (a.isEmpty()) return;
        failed = false;
        String url = "http://" + (a.contains(":") ? a : a + ":8080") + "/hud3.html";
        web.loadUrl(url);
    }

    private void discover() {
        msg.setText("Procurando o PC na rede...");
        new Thread(() -> {
            try (DatagramSocket sock = new DatagramSocket()) {
                sock.setBroadcast(true);
                sock.setSoTimeout(2500);
                byte[] q = "PAINELPC?".getBytes();
                sock.send(new DatagramPacket(q, q.length, InetAddress.getByName("255.255.255.255"), 45454));
                byte[] buf = new byte[64];
                DatagramPacket p = new DatagramPacket(buf, buf.length);
                sock.receive(p);
                String host = p.getAddress().getHostAddress();
                String[] parts = new String(p.getData(), 0, p.getLength()).split(":");
                String addr = host + ":" + (parts.length > 1 ? parts[1] : "8080");
                ui.post(() -> {
                    ipField.setText(addr);
                    prefs.edit().putString("addr", addr).apply();
                    connect();
                });
            } catch (Exception e) {
                ui.post(() -> msg.setText("Não encontrei o PC. Digite o IP manualmente."));
            }
        }).start();
    }

    @Override
    public void onWindowFocusChanged(boolean hasFocus) {
        super.onWindowFocusChanged(hasFocus);
        if (hasFocus) {
            getWindow().getDecorView().setSystemUiVisibility(
                    View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY | View.SYSTEM_UI_FLAG_FULLSCREEN
                            | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_LAYOUT_STABLE
                            | View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN);
        }
    }

    @Override
    public void onBackPressed() {
        showSetup("Toque em Conectar para voltar ao painel.");
    }
}
