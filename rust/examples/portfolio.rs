use axum::{response::Html, routing::get, Router};
use copyblock_axum::Copyblock;

#[tokio::main]
async fn main() -> Result<(), Box<dyn std::error::Error>> {
    let gate = Copyblock::from_env()?;
    let work = Router::new().route(
        "/portfolio",
        get(|| async {
            Html("<title>Portfolio</title><h1>Portfolio</h1><p>This page came from the protected handler.</p>")
        }),
    );
    let app = Router::new()
        .route(
            "/",
            get(|| async { Html("<title>Studio</title><a href='/portfolio'>View portfolio</a>") }),
        )
        .merge(gate.protect(work));

    let listener = tokio::net::TcpListener::bind("127.0.0.1:3030").await?;
    println!("Open http://127.0.0.1:3030/");
    axum::serve(listener, app).await?;
    Ok(())
}
