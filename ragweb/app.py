import os
import requests
from flask import Flask, render_template, request, redirect, url_for, session, flash, jsonify
from flask_socketio import SocketIO, emit

RAG_API_URL = os.environ.get("RAG_API_URL", "http://localhost:5001")
ADMIN_API_KEY = os.environ.get("ADMIN_API_KEY", "changeme")
SECRET_KEY = os.environ.get("SECRET_KEY", "dev-secret-key")

app = Flask(__name__)
app.secret_key = SECRET_KEY
socketio = SocketIO(app, cors_allowed_origins="*", async_mode="eventlet")


# ─── Auth helpers ─────────────────────────────────────────────────────────────

def admin_headers():
    return {"X-Api-Key": ADMIN_API_KEY}


def bot_headers(bot_api_key):
    return {"X-Api-Key": bot_api_key}


# ─── Admin: login ─────────────────────────────────────────────────────────────

@app.route("/login", methods=["GET", "POST"])
def login():
    if request.method == "POST":
        key = request.form.get("api_key", "")
        if key == ADMIN_API_KEY:
            session["authenticated"] = True
            return redirect(url_for("admin_index"))
        flash("Invalid API key.", "danger")
    return render_template("login.html")


@app.route("/logout")
def logout():
    session.clear()
    return redirect(url_for("login"))


def require_admin(f):
    from functools import wraps
    @wraps(f)
    def decorated(*args, **kwargs):
        if not session.get("authenticated"):
            return redirect(url_for("login"))
        return f(*args, **kwargs)
    return decorated


# ─── Admin: bot management ────────────────────────────────────────────────────

@app.route("/")
@require_admin
def admin_index():
    try:
        resp = requests.get(f"{RAG_API_URL}/api/bots", headers=admin_headers(), timeout=10)
        bots = resp.json() if resp.ok else []
    except Exception:
        bots = []
        flash("Could not reach API.", "warning")
    return render_template("admin_index.html", bots=bots)


@app.route("/admin/create", methods=["GET", "POST"])
@require_admin
def admin_create():
    models = _fetch_models()
    if request.method == "POST":
        payload = {
            "name": request.form["name"],
            "llmModel": request.form.get("llm_model", "llama3.2"),
            "embedModel": request.form.get("embed_model", "nomic-embed-text"),
            "systemPrompt": request.form.get("system_prompt", "You are a helpful assistant."),
            "chunkSize": int(request.form.get("chunk_size", 512)),
            "topK": int(request.form.get("top_k", 5)),
        }
        try:
            resp = requests.post(
                f"{RAG_API_URL}/api/bots",
                json=payload,
                headers=admin_headers(),
                timeout=10
            )
            if resp.ok:
                bot = resp.json()
                flash(f"Bot created. API Key: {bot['botApiKey']}", "success")
                return redirect(url_for("admin_bot", bot_id=bot["id"]))
            flash(f"Error: {resp.text}", "danger")
        except Exception as e:
            flash(f"Could not reach API: {e}", "danger")
    return render_template("admin_create.html", models=models)


@app.route("/admin/bot/<bot_id>", methods=["GET"])
@require_admin
def admin_bot(bot_id):
    bot_api_key = request.args.get("key") or session.get(f"bot_key_{bot_id}", "")
    if not bot_api_key:
        flash("Bot API key required. Append ?key=<bot_api_key> to the URL.", "warning")
        return redirect(url_for("admin_index"))
    session[f"bot_key_{bot_id}"] = bot_api_key

    try:
        bot_resp = requests.get(
            f"{RAG_API_URL}/api/bots/{bot_id}",
            headers=bot_headers(bot_api_key),
            timeout=10
        )
        if not bot_resp.ok:
            flash("Could not load bot config.", "danger")
            return redirect(url_for("admin_index"))
        bot = bot_resp.json()

        docs_resp = requests.get(
            f"{RAG_API_URL}/api/bots/{bot_id}/documents",
            headers=bot_headers(bot_api_key),
            timeout=10
        )
        docs = docs_resp.json() if docs_resp.ok else []
        models = _fetch_models()
    except Exception as e:
        flash(f"API error: {e}", "danger")
        return redirect(url_for("admin_index"))

    return render_template("admin_bot.html", bot=bot, docs=docs, models=models, bot_api_key=bot_api_key)


@app.route("/admin/bot/<bot_id>/update", methods=["POST"])
@require_admin
def admin_bot_update(bot_id):
    bot_api_key = session.get(f"bot_key_{bot_id}", "")
    payload = {
        "name": request.form.get("name"),
        "llmModel": request.form.get("llm_model"),
        "embedModel": request.form.get("embed_model"),
        "systemPrompt": request.form.get("system_prompt"),
        "chunkSize": int(request.form.get("chunk_size", 512)),
        "topK": int(request.form.get("top_k", 5)),
    }
    try:
        resp = requests.put(
            f"{RAG_API_URL}/api/bots/{bot_id}",
            json=payload,
            headers=bot_headers(bot_api_key),
            timeout=10
        )
        flash("Config updated." if resp.ok else f"Error: {resp.text}",
              "success" if resp.ok else "danger")
    except Exception as e:
        flash(f"API error: {e}", "danger")
    return redirect(url_for("admin_bot", bot_id=bot_id))


@app.route("/admin/bot/<bot_id>/upload", methods=["POST"])
@require_admin
def admin_bot_upload(bot_id):
    bot_api_key = session.get(f"bot_key_{bot_id}", "")
    file = request.files.get("file")
    if not file:
        flash("No file selected.", "warning")
        return redirect(url_for("admin_bot", bot_id=bot_id))

    try:
        resp = requests.post(
            f"{RAG_API_URL}/api/bots/{bot_id}/documents",
            files={"file": (file.filename, file.stream, file.content_type)},
            headers=bot_headers(bot_api_key),
            timeout=120
        )
        if resp.ok:
            data = resp.json()
            flash(f"Indexed {data['chunkCount']} chunks from {file.filename}.", "success")
        else:
            flash(f"Error: {resp.text}", "danger")
    except Exception as e:
        flash(f"Upload error: {e}", "danger")
    return redirect(url_for("admin_bot", bot_id=bot_id))


@app.route("/admin/bot/<bot_id>/delete_doc/<doc_id>", methods=["POST"])
@require_admin
def admin_delete_doc(bot_id, doc_id):
    bot_api_key = session.get(f"bot_key_{bot_id}", "")
    try:
        requests.delete(
            f"{RAG_API_URL}/api/bots/{bot_id}/documents/{doc_id}",
            headers=bot_headers(bot_api_key),
            timeout=10
        )
    except Exception:
        pass
    return redirect(url_for("admin_bot", bot_id=bot_id))


# ─── Client chat page ─────────────────────────────────────────────────────────

@app.route("/chat/<bot_id>")
def chat(bot_id):
    # Fetch branding (no auth needed beyond botId for basic info)
    bot_name = "Chat"
    try:
        # Use admin key to get bot name for display (MVP shortcut)
        resp = requests.get(
            f"{RAG_API_URL}/api/bots/{bot_id}",
            headers=admin_headers(),
            timeout=5
        )
        if resp.ok:
            bot_name = resp.json().get("name", "Chat")
    except Exception:
        pass
    return render_template("chat.html", bot_id=bot_id, bot_name=bot_name)


# ─── SocketIO chat handler ────────────────────────────────────────────────────

@socketio.on("message")
def handle_message(data):
    bot_id = data.get("bot_id")
    query = data.get("message", "").strip()
    client_id = data.get("client_id")

    if not bot_id or not query:
        emit("response", {"error": "bot_id and message are required."})
        return

    payload = {"query": query}
    if client_id:
        payload["clientId"] = client_id

    try:
        resp = requests.post(
            f"{RAG_API_URL}/api/bots/{bot_id}/chat",
            json=payload,
            timeout=120
        )
        if resp.ok:
            data_resp = resp.json()
            emit("response", {
                "message": data_resp.get("answer", ""),
                "clientId": str(data_resp.get("clientId", ""))
            })
        else:
            emit("response", {"error": f"API error: {resp.status_code}"})
    except Exception as e:
        emit("response", {"error": f"Connection error: {e}"})


# ─── Helpers ──────────────────────────────────────────────────────────────────

def _fetch_models():
    try:
        resp = requests.get(f"{RAG_API_URL}/api/models", timeout=5)
        return resp.json() if resp.ok else []
    except Exception:
        return []


if __name__ == "__main__":
    socketio.run(app, host="0.0.0.0", port=5000, debug=False)
